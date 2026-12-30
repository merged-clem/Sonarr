using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Mono.Unix.Native;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Tv;
using NzbDrone.Mono.Disk;
using NzbDrone.Test.Common;

namespace NzbDrone.Mono.Test.DownloadCleanupTests
{
    // Runs against real files, the rules are about what is on disk
    [TestFixture]
    [Platform(Exclude = "Win")]
    public class DownloadCleanupFixture : TestBase<DownloadCleanupService>
    {
        private string _media;
        private string _downloads;
        private string _tv;
        private string _movies;
        private CleanupClientSnapshot _snapshot;
        private List<string> _clientFiles;
        private FileIdentityProvider _disk;
        private CleanupRemover _remover;

        [SetUp]
        public void Setup()
        {
            _disk = new FileIdentityProvider(new SymbolicLinkResolver(TestLogger));
            _media = _disk.GetRealPath(TempFolder);
            _downloads = Path.Combine(_media, "downloads");
            _tv = Path.Combine(_media, "TV Shows");
            _movies = Path.Combine(_media, "Movies");
            _snapshot = new CleanupClientSnapshot();
            _clientFiles = new List<string>();

            foreach (var folder in new[] { _downloads, _tv, _movies })
            {
                Directory.CreateDirectory(folder);
            }

            Mocker.GetMock<IRootFolderService>().Setup(s => s.All()).Returns(new List<RootFolder> { new() { Path = _tv } });
            Mocker.GetMock<ISeriesService>().Setup(s => s.GetAllSeriesPaths()).Returns(new Dictionary<int, string>());
            Mocker.GetMock<IConfigService>().SetupGet(s => s.RecycleBin).Returns(string.Empty);

            Mocker.GetMock<ICleanupClientService>().Setup(s => s.GetSnapshot()).Returns(() => _snapshot);
            Mocker.GetMock<ICleanupClientService>().Setup(s => s.GetFilePaths(It.IsAny<CleanupClientItem>())).Returns(() => _clientFiles);
            Mocker.GetMock<ICleanupClientService>().Setup(s => s.RemoveWithData(It.IsAny<CleanupClientItem>())).Callback(() => _clientFiles.ForEach(File.Delete));

            Mocker.SetConstant<IFileIdentityProvider>(_disk);
            Mocker.SetConstant<ICleanupFolderValidator>(Mocker.Resolve<CleanupFolderValidator>());
            Mocker.SetConstant<ICleanupScanner>(Mocker.Resolve<CleanupScanner>());
            _remover = Mocker.Resolve<CleanupRemover>();
            _remover.ClientTimeout = TimeSpan.FromMilliseconds(300);
            Mocker.SetConstant<ICleanupRemover>(_remover);
        }

        [TearDown]
        public void RestorePermissions()
        {
            foreach (var folder in Directory.GetDirectories(_media, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            {
                Syscall.chmod(folder, FilePermissions.S_IRWXU);
            }
        }

        private static string Write(string path, string contents)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, contents);

            return path;
        }

        private static void Link(string source, string destination)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            Syscall.link(source, destination).Should().Be(0);
        }

        private static void NotRoot()
        {
            if (Syscall.geteuid() == 0)
            {
                Assert.Inconclusive("Root can read everything");
            }
        }

        private string GivenLinked(string name = "Show.S01E01", string contents = "episode one")
        {
            var path = Write(Path.Combine(_downloads, name, name + ".mkv"), contents);
            Link(path, Path.Combine(_tv, "Show", name + ".mkv"));

            return path;
        }

        private string GivenCopy(string name = "Show.S01E02", string contents = "episode two")
        {
            Write(Path.Combine(_tv, "Show", name + ".mkv"), contents);

            return Write(Path.Combine(_downloads, name, name + ".mkv"), contents);
        }

        private CleanupClientItem GivenClientItem(string path, params string[] files)
        {
            var item = new CleanupClientItem { ClientId = 1, ClientName = "qBittorrent", DownloadId = path, Title = "Title", IsOwn = true, IsFinished = true, IsSeeding = true, Paths = new List<string> { path } };

            _snapshot.Items.Add(item);
            _clientFiles.AddRange(files);

            return item;
        }

        private CleanupScan Scan(string downloads = null, params string[] libraries)
        {
            Subject.Execute(new ScanDownloadsCommand
            {
                DownloadsFolder = downloads ?? _downloads,
                LibraryFolders = libraries.Any() ? libraries.ToList() : new List<string> { _tv, _movies }
            });

            return Subject.GetState().Scan;
        }

        private CleanupRemovalResult Remove(CleanupScan scan, string id)
        {
            Subject.Execute(new RemoveDownloadsCommand { ScanId = scan.Id, DownloadIds = new List<string> { id } });

            return Subject.GetState().LastRemoval.Single();
        }

        private void AssertRefused(CleanupRemovalResult result, CleanupReason reason)
        {
            result.IsRemoved.Should().BeFalse();
            result.FilesDeleted.Should().Be(0);
            result.Problem.Reason.Should().Be(reason);
            Mocker.GetMock<ICleanupClientService>().Verify(s => s.RemoveWithData(It.IsAny<CleanupClientItem>()), Times.Never());
        }

        private void AssertNotRemovable(CleanupScan scan, CleanupStatus status, CleanupReason reason)
        {
            var download = scan.Downloads.Single();

            download.Status.Should().Be(status);
            download.CanRemove.Should().BeFalse();
            download.Reasons.Select(r => r.Reason).Should().Contain(reason);
        }

        [Test]
        public void should_recognise_hardlink_and_free_nothing()
        {
            GivenLinked();

            var download = Scan().Downloads.Single();

            download.Status.Should().Be(CleanupStatus.Linked);
            download.CanRemove.Should().BeTrue();
            download.BytesFreed.Should().Be(0);
            download.Files.Single().LibraryPath.Should().Be(Path.Combine(_tv, "Show", "Show.S01E01.mkv"));
        }

        [Test]
        public void should_recognise_copy_with_another_name_and_free_its_size()
        {
            Write(Path.Combine(_movies, "A Movie (2020).mkv"), "a movie");
            Write(Path.Combine(_downloads, "a.movie.mkv"), "a movie");

            var download = Scan().Downloads.Single();

            download.Status.Should().Be(CleanupStatus.Copy);
            download.CanRemove.Should().BeTrue();
            download.BytesFreed.Should().Be(7);
            download.Files.Single().LibraryPath.Should().Be(Path.Combine(_movies, "A Movie (2020).mkv"));
        }

        [Test]
        public void should_not_match_same_name_and_size_with_other_contents()
        {
            Write(Path.Combine(_tv, "Show.S01E01.mkv"), "episode 1");
            Write(Path.Combine(_downloads, "Show.S01E01.mkv"), "episode 2");

            AssertNotRemovable(Scan(), CleanupStatus.NotInLibrary, CleanupReason.MissingFromLibrary);
        }

        [Test]
        public void should_find_difference_at_the_end_of_a_large_file()
        {
            var contents = new string('a', (3 * 1024 * 1024) + 10);

            Write(Path.Combine(_tv, "Show.S01E01.mkv"), contents + "b");
            Write(Path.Combine(_downloads, "Show.S01E01.mkv"), contents + "c");

            Scan().Downloads.Single().Status.Should().Be(CleanupStatus.NotInLibrary);
        }

        [Test]
        public void should_not_offer_download_when_one_of_its_videos_is_missing()
        {
            GivenLinked();
            Write(Path.Combine(_downloads, "Show.S01E01", "Show.S01E09.mkv"), "episode nine");

            AssertNotRemovable(Scan(), CleanupStatus.NotInLibrary, CleanupReason.MissingFromLibrary);
        }

        [Test]
        public void should_not_offer_download_with_subtitles_that_are_not_in_the_library()
        {
            GivenLinked();
            Write(Path.Combine(_downloads, "Show.S01E01", "Subs", "English.srt"), "subtitles");

            AssertNotRemovable(Scan(), CleanupStatus.NotInLibrary, CleanupReason.MissingFromLibrary);
        }

        [Test]
        public void should_allow_release_notes_and_sample_and_mark_them_as_extra()
        {
            GivenLinked(contents: new string('a', 100));
            Write(Path.Combine(_downloads, "Show.S01E01", "show.nfo"), "notes");
            Write(Path.Combine(_downloads, "Show.S01E01", "Sample", "show-sample.mkv"), "sample");

            var download = Scan().Downloads.Single();

            download.CanRemove.Should().BeTrue();
            download.Files.Count(f => f.Status == CleanupFileStatus.Extra).Should().Be(2);
        }

        [Test]
        public void should_not_treat_episode_named_sample_as_a_sample()
        {
            GivenLinked(contents: new string('a', 100));
            Write(Path.Combine(_downloads, "Show.S01E01", "Show.S01E02.The.Sample.mkv"), new string('b', 90));

            AssertNotRemovable(Scan(), CleanupStatus.NotInLibrary, CleanupReason.MissingFromLibrary);
        }

        [TestCase("Show.S01E02.mkv.!qB", CleanupStatus.Downloading, CleanupReason.Incomplete)]
        [TestCase("Show.S01E02.mkv.part", CleanupStatus.Downloading, CleanupReason.Incomplete)]
        [TestCase("show.rar", CleanupStatus.NeedsChecking, CleanupReason.Archive)]
        [TestCase("show.r00", CleanupStatus.NeedsChecking, CleanupReason.Archive)]
        [TestCase("show.001", CleanupStatus.NeedsChecking, CleanupReason.Archive)]
        [TestCase("show.zip", CleanupStatus.NeedsChecking, CleanupReason.Archive)]
        public void should_not_offer_download_with(string file, CleanupStatus status, CleanupReason reason)
        {
            GivenLinked();
            Write(Path.Combine(_downloads, "Show.S01E01", file), "data");

            AssertNotRemovable(Scan(), status, reason);
        }

        [Test]
        public void should_not_offer_download_without_video()
        {
            Write(Path.Combine(_downloads, "Book", "book.txt"), "text");

            AssertNotRemovable(Scan(), CleanupStatus.NeedsChecking, CleanupReason.NoVideo);
        }

        [Test]
        public void should_not_follow_symbolic_link_in_downloads()
        {
            GivenLinked();
            File.CreateSymbolicLink(Path.Combine(_downloads, "Show.S01E01", "library"), _tv);

            var scan = Scan();

            AssertNotRemovable(scan, CleanupStatus.NeedsChecking, CleanupReason.SymbolicLink);
            scan.Downloads.Single().Files.Should().HaveCount(2);
        }

        [Test]
        public void should_not_count_symbolic_link_in_library_as_a_copy()
        {
            var path = Write(Path.Combine(_downloads, "Show.S01E01.mkv"), "episode one");
            File.CreateSymbolicLink(Path.Combine(_tv, "Show.S01E01.mkv"), path);

            AssertNotRemovable(Scan(), CleanupStatus.NotInLibrary, CleanupReason.MissingFromLibrary);
        }

        [TestCase("#recycle")]
        [TestCase(".Trash-1000")]
        [TestCase("bin")]
        public void should_not_count_file_in_recycle_bin_as_a_copy(string folder)
        {
            Mocker.GetMock<IConfigService>().SetupGet(s => s.RecycleBin).Returns(Path.Combine(_tv, "bin"));
            Write(Path.Combine(_tv, folder, "Show.S01E01.mkv"), "episode one");
            Write(Path.Combine(_downloads, "Show.S01E01.mkv"), "episode one");

            AssertNotRemovable(Scan(), CleanupStatus.NotInLibrary, CleanupReason.MissingFromLibrary);
        }

        [Test]
        public void should_mark_only_the_unreadable_download()
        {
            NotRoot();
            GivenLinked();
            GivenLinked("Show.S01E03", "episode three");
            Syscall.chmod(Path.Combine(_downloads, "Show.S01E03"), 0);

            var scan = Scan();

            scan.Downloads.Single(d => d.Id == "Show.S01E01").CanRemove.Should().BeTrue();

            var unreadable = scan.Downloads.Single(d => d.Id == "Show.S01E03");
            unreadable.CanRemove.Should().BeFalse();
            unreadable.Status.Should().Be(CleanupStatus.NeedsChecking);
            unreadable.Reasons.Select(r => r.Reason).Should().Contain(CleanupReason.Unreadable);
        }

        [Test]
        public void should_not_offer_anything_when_part_of_the_library_is_unreadable()
        {
            NotRoot();
            GivenLinked();
            Directory.CreateDirectory(Path.Combine(_movies, "Private"));
            Syscall.chmod(Path.Combine(_movies, "Private"), 0);

            var scan = Scan();

            scan.IsComplete.Should().BeFalse();
            scan.Downloads.Should().OnlyContain(d => !d.CanRemove);
            AssertRefused(Remove(scan, "Show.S01E01"), CleanupReason.ScanIncomplete);
        }

        [Test]
        public void should_forget_previous_result_when_scan_fails()
        {
            GivenLinked();
            var scan = Scan();

            Assert.Throws<CommandFailedException>(() => Scan(Path.Combine(_media, "missing")));

            Subject.GetState().Scan.Should().BeNull();
            Subject.GetState().Error.Should().NotBeNullOrEmpty();
            Assert.Throws<CommandFailedException>(() => Remove(scan, "Show.S01E01"));
        }

        [Test]
        public void should_refuse_when_inodes_are_not_available()
        {
            var disk = new Mock<IFileIdentityProvider>();
            disk.SetupGet(d => d.IsSupported).Returns(false);
            Mocker.SetConstant(disk.Object);
            Mocker.SetConstant<ICleanupFolderValidator>(new CleanupFolderValidator(disk.Object, null, null, null, Mocker.Resolve<NzbDrone.Core.Localization.ILocalizationService>()));

            Assert.Throws<CommandFailedException>(() => Scan());
            Subject.GetState().Error.Should().Be("DownloadCleanupInodesUnavailable");
        }

        [Test]
        public void should_refuse_overlapping_folders()
        {
            var link = Path.Combine(_media, "link");
            Directory.CreateSymbolicLink(link, _downloads);
            Directory.CreateDirectory(Path.Combine(_downloads, "tv"));

            // The same, inside, around, through a link and through ".."
            Assert.Throws<CommandFailedException>(() => Scan(_downloads, _downloads));
            Assert.Throws<CommandFailedException>(() => Scan(_downloads, Path.Combine(_downloads, "tv")));
            Assert.Throws<CommandFailedException>(() => Scan(_media, _movies));
            Assert.Throws<CommandFailedException>(() => Scan(_downloads, link));
            Assert.Throws<CommandFailedException>(() => Scan(_downloads, Path.Combine(_movies, "..", "downloads")));
        }

        [Test]
        public void should_refuse_root_folder_as_downloads_when_it_is_not_selected()
        {
            Assert.Throws<CommandFailedException>(() => Scan(_tv, _movies));
        }

        [Test]
        public void should_not_offer_file_that_is_seen_twice_but_has_one_name()
        {
            // What a second mount of the same folder looks like
            var path = Write(Path.Combine(_downloads, "Show.S01E01.mkv"), "episode one");
            var seen = Path.Combine(_tv, "Show.S01E01.mkv");
            var disk = new Mock<IFileIdentityProvider>();

            disk.SetupGet(d => d.IsSupported).Returns(true);
            disk.Setup(d => d.GetRealPath(It.IsAny<string>())).Returns<string>(p => p);
            disk.Setup(d => d.GetEntries(It.IsAny<string>())).Returns<string>(p => p == _tv ? new List<string> { seen } : _disk.GetEntries(p));
            disk.Setup(d => d.GetIdentity(It.IsAny<string>())).Returns<string>(p => _disk.GetIdentity(p == seen ? path : p));

            Mocker.SetConstant(disk.Object);
            Mocker.SetConstant<ICleanupScanner>(new CleanupScanner(disk.Object, Mocker.GetMock<ICleanupClientService>().Object, Mocker.Resolve<NzbDrone.Core.Localization.ILocalizationService>(), TestLogger));

            AssertNotRemovable(Scan(), CleanupStatus.NeedsChecking, CleanupReason.Unverified);
        }

        [Test]
        public void should_delete_link_and_keep_library_file()
        {
            GivenLinked();
            Write(Path.Combine(_downloads, "Show.S01E01", "show.nfo"), "notes");

            var result = Remove(Scan(), "Show.S01E01");

            result.IsRemoved.Should().BeTrue();
            result.FilesDeleted.Should().Be(2);
            result.BytesFreed.Should().Be(5);
            Directory.Exists(Path.Combine(_downloads, "Show.S01E01")).Should().BeFalse();
            Directory.Exists(_downloads).Should().BeTrue();
            File.ReadAllText(Path.Combine(_tv, "Show", "Show.S01E01.mkv")).Should().Be("episode one");
            Subject.GetState().Scan.Downloads.Should().BeEmpty();
        }

        [Test]
        public void should_delete_copy_and_keep_library_file()
        {
            GivenCopy();

            var result = Remove(Scan(), "Show.S01E02");

            result.IsRemoved.Should().BeTrue();
            result.BytesFreed.Should().Be(11);
            File.ReadAllText(Path.Combine(_tv, "Show", "Show.S01E02.mkv")).Should().Be("episode two");
        }

        [Test]
        public void should_only_delete_selected_download()
        {
            var linked = GivenLinked();
            var copy = GivenCopy();

            Remove(Scan(), "Show.S01E02").IsRemoved.Should().BeTrue();

            File.Exists(copy).Should().BeFalse();
            File.Exists(linked).Should().BeTrue();
        }

        [Test]
        public void should_not_delete_download_that_was_not_offered()
        {
            var path = Write(Path.Combine(_downloads, "Show.S01E09.mkv"), "episode nine");

            AssertRefused(Remove(Scan(), "Show.S01E09.mkv"), CleanupReason.MissingFromLibrary);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_refuse_when_download_changed_after_scan()
        {
            var path = GivenCopy();
            var scan = Scan();
            var modified = File.GetLastWriteTimeUtc(path);
            File.WriteAllText(path, "episode 2!!");

            // Writes this close together can get the same timestamp
            File.SetLastWriteTimeUtc(path, modified.AddSeconds(1));

            AssertRefused(Remove(scan, "Show.S01E02"), CleanupReason.Changed);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_refuse_when_library_copy_changed_but_kept_size_and_time()
        {
            var path = GivenCopy();
            var library = Path.Combine(_tv, "Show", "Show.S01E02.mkv");
            var scan = Scan();
            var modified = File.GetLastWriteTimeUtc(library);
            File.WriteAllText(library, "episode 2!!");
            File.SetLastWriteTimeUtc(library, modified);

            AssertRefused(Remove(scan, "Show.S01E02"), CleanupReason.LibraryChanged);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_not_delete_last_copy_when_library_file_is_gone()
        {
            var linked = GivenLinked();
            var copy = GivenCopy();
            var scan = Scan();
            Directory.Delete(Path.Combine(_tv, "Show"), true);

            AssertRefused(Remove(scan, "Show.S01E01"), CleanupReason.LibraryChanged);
            AssertRefused(Remove(Subject.GetState().Scan, "Show.S01E02"), CleanupReason.LibraryChanged);
            File.Exists(linked).Should().BeTrue();
            File.Exists(copy).Should().BeTrue();
        }

        [Test]
        public void should_refuse_when_library_file_became_a_symbolic_link_to_the_download()
        {
            var path = GivenCopy();
            var library = Path.Combine(_tv, "Show", "Show.S01E02.mkv");
            var scan = Scan();
            File.Delete(library);
            File.CreateSymbolicLink(library, path);

            AssertRefused(Remove(scan, "Show.S01E02"), CleanupReason.LibraryChanged);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_refuse_when_file_was_added_after_scan()
        {
            var path = GivenLinked();
            var scan = Scan();
            Write(Path.Combine(_downloads, "Show.S01E01", "Show.S01E02.mkv"), "new");

            AssertRefused(Remove(scan, "Show.S01E01"), CleanupReason.Changed);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_not_delete_through_folder_that_became_a_symbolic_link()
        {
            GivenLinked();
            var scan = Scan();
            var outside = Path.Combine(_media, "outside");
            Directory.Move(Path.Combine(_downloads, "Show.S01E01"), outside);
            Directory.CreateSymbolicLink(Path.Combine(_downloads, "Show.S01E01"), outside);

            Remove(scan, "Show.S01E01").IsRemoved.Should().BeFalse();
            File.Exists(Path.Combine(outside, "Show.S01E01.mkv")).Should().BeTrue();
        }

        [Test]
        public void should_refuse_path_outside_downloads()
        {
            var outside = Write(Path.Combine(_media, "other", "Show.S01E02.mkv"), "episode two");
            Write(Path.Combine(_tv, "Show.S01E02.mkv"), "episode two");
            var path = Path.Combine(_downloads, "..", "other", "Show.S01E02.mkv");
            var download = new CleanupDownload
            {
                Id = "x",
                Path = path,
                CanRemove = true,
                Files = new List<CleanupFile> { new() { Path = path, Status = CleanupFileStatus.Copy, LibraryPath = Path.Combine(_tv, "Show.S01E02.mkv"), Identity = _disk.GetIdentity(path) } }
            };

            AssertRefused(_remover.Remove(download, new CleanupFolders(_downloads, new List<string> { _tv }, null), _ => { }), CleanupReason.OutsideDownloads);
            File.Exists(outside).Should().BeTrue();
        }

        [Test]
        public void should_report_when_deleting_is_not_permitted()
        {
            NotRoot();
            var path = GivenLinked();
            var scan = Scan();
            Syscall.chmod(Path.GetDirectoryName(path), FilePermissions.S_IRUSR | FilePermissions.S_IXUSR);

            AssertRefused(Remove(scan, "Show.S01E01"), CleanupReason.DeleteFailed);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_not_use_result_of_another_scan()
        {
            GivenLinked();
            Scan();

            Assert.Throws<CommandFailedException>(() => Subject.Execute(new RemoveDownloadsCommand { ScanId = "old", DownloadIds = new List<string> { "Show.S01E01" } }));
        }

        [Test]
        public void should_remove_through_client_that_holds_the_download()
        {
            var path = GivenLinked();
            Write(Path.Combine(_downloads, "Show.S01E01", "added.nfo"), "notes");
            GivenClientItem(Path.GetDirectoryName(path), path);

            var result = Remove(Scan(), "Show.S01E01");

            result.IsRemoved.Should().BeTrue();
            result.FilesDeleted.Should().Be(2);
            Mocker.GetMock<ICleanupClientService>().Verify(s => s.RemoveWithData(It.IsAny<CleanupClientItem>()), Times.Once());
            Directory.Exists(Path.GetDirectoryName(path)).Should().BeFalse();
            File.Exists(Path.Combine(_tv, "Show", "Show.S01E01.mkv")).Should().BeTrue();
        }

        [Test]
        public void should_leave_comparing_contents_to_the_caller_when_asked()
        {
            var copy = GivenCopy();
            var linked = GivenLinked();
            var different = Write(Path.Combine(_downloads, "Show.S01E03", "Show.S01E03.mkv"), "episode 222");
            var scanner = Mocker.Resolve<CleanupScanner>();

            var files = scanner.Scan(new CleanupFolders(_downloads, new List<string> { _tv }, null), _ => { }, false).Downloads.SelectMany(d => d.Files).ToList();

            files.Single(f => f.Path == linked).Status.Should().Be(CleanupFileStatus.Linked);
            files.Single(f => f.Path == copy).Status.Should().Be(CleanupFileStatus.NotInLibrary);
            scanner.FindCopy(files.Single(f => f.Path == copy)).Should().Be(Path.Combine(_tv, "Show", "Show.S01E02.mkv"));
            files.Single(f => f.Path == different).SameSizeLibraryPaths.Should().NotBeEmpty();
            scanner.FindCopy(files.Single(f => f.Path == different)).Should().BeNull();
        }

        [Test]
        public void should_say_which_client_item_it_is_when_another_client_has_a_problem()
        {
            var path = GivenLinked();
            var item = GivenClientItem(path, path);
            _snapshot.Problems.Add("Other client is disabled");

            var scan = Scan();

            AssertNotRemovable(scan, CleanupStatus.Linked, CleanupReason.ClientUnavailable);
            scan.Downloads.Single().ClientItem.Should().Be(item);
        }

        [Test]
        public void should_list_downloads_in_category_folder_separately()
        {
            var first = Write(Path.Combine(_downloads, "tv", "Show.S01E01", "a.mkv"), "episode one");
            Write(Path.Combine(_downloads, "tv", "Show.S01E02", "b.mkv"), "episode two");
            GivenClientItem(Path.GetDirectoryName(first), first);

            Scan().Downloads.Select(d => d.Id).Should().Equal("tv/Show.S01E01", "tv/Show.S01E02");
        }

        [Test]
        public void should_not_offer_download_of_another_app()
        {
            var path = GivenLinked();
            var item = GivenClientItem(path, path);
            item.IsOwn = false;
            item.Category = "radarr";

            AssertNotRemovable(Scan(), CleanupStatus.Linked, CleanupReason.OtherCategory);
        }

        [Test]
        public void should_not_offer_download_without_category()
        {
            var path = GivenLinked();
            GivenClientItem(path, path).IsOwn = false;

            AssertNotRemovable(Scan(), CleanupStatus.Linked, CleanupReason.OwnershipUnclear);
        }

        [Test]
        public void should_treat_unfinished_client_item_as_downloading()
        {
            var path = GivenLinked();
            GivenClientItem(path, path).IsFinished = false;

            AssertNotRemovable(Scan(), CleanupStatus.Downloading, CleanupReason.ClientNotFinished);
        }

        [Test]
        public void should_not_offer_download_that_two_client_items_use()
        {
            var path = GivenLinked();
            GivenClientItem(path, path);
            GivenClientItem(Path.GetDirectoryName(path));

            AssertNotRemovable(Scan(), CleanupStatus.Linked, CleanupReason.SeveralClientItems);
        }

        [Test]
        public void should_not_offer_download_when_client_uses_paths_that_do_not_exist()
        {
            GivenLinked();
            GivenClientItem("/somewhere/else/Show.S01E01");

            AssertNotRemovable(Scan(), CleanupStatus.Linked, CleanupReason.ClientUnavailable);
        }

        [Test]
        public void should_not_offer_download_with_same_name_as_missing_client_path()
        {
            GivenLinked();
            var other = Write(Path.Combine(_media, "other.mkv"), "other");
            GivenClientItem(other);
            GivenClientItem("/somewhere/else/Show.S01E01");

            AssertNotRemovable(Scan(), CleanupStatus.Linked, CleanupReason.OwnershipUnclear);
        }

        [Test]
        public void should_refuse_when_client_became_unreachable()
        {
            var path = GivenLinked();
            var scan = Scan();
            _snapshot = new CleanupClientSnapshot { Problems = new List<string> { "unreachable" } };

            AssertRefused(Remove(scan, "Show.S01E01"), CleanupReason.ClientUnavailable);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_refuse_when_client_picked_up_the_download_after_scan()
        {
            var path = GivenLinked();
            var scan = Scan();
            GivenClientItem(path, path);

            AssertRefused(Remove(scan, "Show.S01E01"), CleanupReason.OwnershipUnclear);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_refuse_when_client_would_delete_a_file_that_was_not_checked()
        {
            var path = GivenLinked();
            var other = Write(Path.Combine(_media, "other.mkv"), "other");
            GivenClientItem(Path.GetDirectoryName(path), path, other);

            AssertRefused(Remove(Scan(), "Show.S01E01"), CleanupReason.ClientFilesDiffer);
            File.Exists(other).Should().BeTrue();
        }

        [Test]
        public void should_report_files_the_client_left_behind()
        {
            var path = GivenLinked();
            GivenClientItem(Path.GetDirectoryName(path), path);
            Mocker.GetMock<ICleanupClientService>().Setup(s => s.RemoveWithData(It.IsAny<CleanupClientItem>()));

            var result = Remove(Scan(), "Show.S01E01");

            result.IsRemoved.Should().BeFalse();
            result.Problem.Reason.Should().Be(CleanupReason.DeleteFailed);
            File.Exists(path).Should().BeTrue();
        }

        [Test]
        public void should_count_freed_space_once_for_links_that_are_deleted_together()
        {
            Write(Path.Combine(_tv, "Show.S01E02.mkv"), "episode two");
            var path = Write(Path.Combine(_downloads, "a.mkv"), "episode two");
            Link(path, Path.Combine(_downloads, "b.mkv"));

            var scan = Scan();

            scan.Downloads.Should().OnlyContain(d => d.CanRemove && d.BytesFreed == 0);
            Subject.GetPreview(scan.Id, new List<string> { "a.mkv" }).BytesFreed.Should().Be(0);
            Subject.GetPreview(scan.Id, new List<string> { "a.mkv", "b.mkv" }).BytesFreed.Should().Be(11);
        }

        [Test]
        public void should_suggest_folders()
        {
            Directory.CreateDirectory(Path.Combine(_media, "#recycle"));
            Directory.CreateDirectory(Path.Combine(_downloads, "tv-sonarr"));
            _snapshot.OutputFolders.Add(Path.Combine(_downloads, "tv-sonarr"));

            var defaults = Subject.GetDefaults();

            defaults.DownloadsFolder.Should().Be(_downloads);
            defaults.LibraryFolders.Should().Equal(_tv);
            defaults.OtherFolders.Should().Equal(_movies);
        }
    }
}
