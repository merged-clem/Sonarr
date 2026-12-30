using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.DownloadMatching;
using NzbDrone.Core.Localization;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.MediaFiles.EpisodeImport.Manual;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.DownloadMatchingTests
{
    [TestFixture]
    [Platform(Exclude = "Win")]
    public class DownloadMatchServiceFixture : CoreTest<DownloadMatchService>
    {
        private const string FilePath = "/media/downloads/Show/Show.S01E01.mkv";

        private FileIdentity _identity;
        private CleanupDownload _download;
        private DownloadMatchFile _file;
        private CleanupClientSnapshot _snapshot;
        private List<Episode> _episodes;
        private List<ImportRejection> _rejections;

        [SetUp]
        public void Setup()
        {
            _identity = new FileIdentity(1, 10, 1, 100, 1, 1, FileIdentityType.File);
            _download = new CleanupDownload { Id = "Show", Path = "/media/downloads/Show", Files = { new CleanupFile { Path = FilePath, RelativePath = "Show.S01E01.mkv", Identity = _identity } } };
            _snapshot = new CleanupClientSnapshot();
            _rejections = new List<ImportRejection>();
            _episodes = new List<Episode> { new() { Id = 1, SeriesId = 5 } };
            _file = new DownloadMatchFile
            {
                Path = FilePath,
                RelativePath = "Show/Show.S01E01.mkv",
                Identity = _identity,
                Series = new Series { Id = 5, Path = "/media/tv/Show" },
                EpisodeIds = new List<int> { 1 },
                Download = _download
            };

            Mocker.GetMock<IDownloadsFolderService>().Setup(s => s.GetStatus(It.IsAny<string>())).Returns(new DownloadsFolderStatus { Path = "/media/downloads" });
            Mocker.GetMock<IRootFolderService>().Setup(s => s.All()).Returns(new List<RootFolder> { new() { Path = "/media/tv" } });
            Mocker.GetMock<IRootFolderService>().Setup(s => s.GetBestRootFolderPath(It.IsAny<string>())).Returns("/media/tv");
            Mocker.GetMock<ICleanupFolderValidator>().Setup(s => s.Resolve(It.IsAny<string>(), It.IsAny<IEnumerable<string>>())).Returns(new CleanupFolders("/media/downloads", new List<string>(), null));
            Mocker.GetMock<ICleanupScanner>().Setup(s => s.Scan(It.IsAny<CleanupFolders>(), It.IsAny<Action<CleanupProgress>>(), false))
                  .Returns(() => new CleanupScan { DownloadsFolder = "/media/downloads", Downloads = { _download } });
            Mocker.GetMock<ICleanupClientService>().Setup(s => s.GetSnapshot()).Returns(() => _snapshot);
            Mocker.GetMock<IConfigService>().SetupGet(s => s.CopyUsingHardlinks).Returns(true);
            Mocker.GetMock<IEpisodeService>().Setup(s => s.GetEpisodes(It.IsAny<IEnumerable<int>>())).Returns(() => _episodes);

            Mocker.GetMock<IFileIdentityProvider>().Setup(s => s.GetRealPath(It.IsAny<string>())).Returns<string>(p => p);
            Mocker.GetMock<IFileIdentityProvider>().Setup(s => s.GetIdentity(It.IsAny<string>())).Returns<string>(p => new FileIdentity(1, (ulong)p.Length + 1000, 1, 0, 1, 1, FileIdentityType.Folder));
            Mocker.GetMock<IFileIdentityProvider>().Setup(s => s.GetIdentity(FilePath)).Returns(() => _identity);

            GivenMount(FilePath, "/media");
            GivenMount("/media/tv", "/media");

            Mocker.GetMock<ILocalizationService>().Setup(s => s.GetLocalizedString(It.IsAny<string>())).Returns<string>(k => k);
            Mocker.GetMock<ILocalizationService>().Setup(s => s.GetLocalizedString(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>())).Returns<string, Dictionary<string, object>>((k, _) => k);

            Mocker.GetMock<IDownloadMatcher>().Setup(s => s.GetImportItem(_file)).Returns(() => new ManualImportItem { Path = FilePath, Rejections = _rejections });
            Mocker.GetMock<IDownloadMatcher>().Setup(s => s.Match(It.IsAny<CleanupScan>(), It.IsAny<Action<CleanupProgress>>()))
                  .Returns(() => new Dictionary<int, EpisodeDownloadMatch>
                  {
                      { 1, new EpisodeDownloadMatch { EpisodeId = 1, SeriesId = 5, State = DownloadMatchState.Ready, Files = { _file } } },
                      { 2, new EpisodeDownloadMatch { EpisodeId = 2, SeriesId = 5, State = DownloadMatchState.NotFound } }
                  });
        }

        private void GivenMount(string path, string root)
        {
            var mount = new Mock<IMount>();
            mount.SetupGet(m => m.RootDirectory).Returns(root);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetMount(path)).Returns(mount.Object);
        }

        private void GivenClientItem(bool isFinished, bool isSeeding)
        {
            _snapshot.Items.Add(new CleanupClientItem { ClientId = 1, ClientName = "qBittorrent", DownloadId = "A", IsOwn = true, IsFinished = isFinished, IsSeeding = isSeeding, Paths = { _download.Path } });
        }

        private void WhenChecked()
        {
            Subject.Execute(new FindDownloadedEpisodesCommand());
        }

        private DownloadMatchImportItem WhenReviewed(params int[] episodeIds)
        {
            WhenChecked();

            return Subject.GetImportItems(episodeIds.ToList()).Single();
        }

        [Test]
        public void should_say_nothing_about_episodes_before_a_check()
        {
            Subject.GetStatus().Scan.Should().BeNull();
            Subject.GetByEpisodes(new List<int> { 1 }).Should().BeEmpty();
        }

        [Test]
        public void should_leave_out_episodes_that_were_not_checked()
        {
            WhenChecked();

            Subject.GetByEpisodes(new List<int> { 2, 3 }).Should().ContainSingle(m => m.EpisodeId == 2);
        }

        [Test]
        public void should_forget_the_previous_result_and_keep_the_reason_when_folder_is_unreadable()
        {
            WhenChecked();
            Mocker.GetMock<IDownloadsFolderService>().Setup(s => s.GetStatus(It.IsAny<string>())).Returns(new DownloadsFolderStatus { Problem = DownloadsFolderProblem.NotReadable, Message = "Can't open" });

            Assert.Throws<CommandFailedException>(WhenChecked);

            Subject.GetStatus().Scan.Should().BeNull();
            Subject.GetStatus().Failure.Problem.Should().Be(DownloadsFolderProblem.NotReadable);
            Subject.GetStatus().IsScanning.Should().BeFalse();
            Subject.GetByEpisodes(new List<int> { 1 }).Should().BeEmpty();
        }

        [Test]
        public void should_not_say_not_found_when_reading_fails_halfway()
        {
            Mocker.GetMock<ICleanupScanner>().Setup(s => s.Scan(It.IsAny<CleanupFolders>(), It.IsAny<Action<CleanupProgress>>(), false)).Throws(new IOException("Gone"));

            Assert.Throws<CommandFailedException>(WhenChecked);

            Subject.GetStatus().Scan.Should().BeNull();
            Subject.GetStatus().Failure.Message.Should().Be("Gone");
        }

        [Test]
        public void should_report_parts_that_could_not_be_read()
        {
            _download.Files.Add(new CleanupFile { Path = "/media/downloads/Show/secret", Status = CleanupFileStatus.Unreadable });

            WhenChecked();

            Subject.GetStatus().Scan.Problems.Should().ContainSingle();
        }

        [Test]
        public void should_forget_an_episode_once_it_is_imported()
        {
            WhenChecked();

            Subject.Handle(new EpisodeImportedEvent(new LocalEpisode { Episodes = _episodes }, new EpisodeFile(), new List<DeletedEpisodeFile>(), true, null));

            Subject.GetBySeries(5).Should().ContainSingle(m => m.EpisodeId == 2);
            Subject.GetEpisodeIds(new List<DownloadMatchState> { DownloadMatchState.Ready }).Should().BeEmpty();
        }

        [Test]
        public void should_filter_episodes_by_state()
        {
            WhenChecked();

            Subject.GetEpisodeIds(new List<DownloadMatchState> { DownloadMatchState.Ready }).Should().Equal(1);
            Subject.GetEpisodeIds(new List<DownloadMatchState>()).Should().BeEmpty();
        }

        [Test]
        public void should_preselect_certain_match()
        {
            var item = WhenReviewed(1);

            item.IsPreselected.Should().BeTrue();
            item.CopyMode.Should().Be(DownloadCopyMode.HardLink);
        }

        [TestCase(DownloadMatchConfidence.Likely)]
        [TestCase(DownloadMatchConfidence.Uncertain)]
        public void should_not_preselect_when_not_certain(DownloadMatchConfidence confidence)
        {
            _file.Confidence = confidence;

            WhenReviewed().IsPreselected.Should().BeFalse();
        }

        [Test]
        public void should_not_preselect_when_rejected_since()
        {
            _rejections.Add(new ImportRejection(ImportRejectionReason.Sample, "Sample"));

            WhenReviewed().IsPreselected.Should().BeFalse();
        }

        [Test]
        public void should_not_preselect_when_episode_got_a_file_since()
        {
            _episodes.Single().EpisodeFileId = 7;

            WhenReviewed().IsPreselected.Should().BeFalse();
        }

        [Test]
        public void should_reject_file_that_changed_since()
        {
            WhenChecked();
            _identity = _identity with { Size = 200 };

            var item = Subject.GetImportItems(new List<int> { 1 }).Single();

            item.IsPreselected.Should().BeFalse();
            item.Item.Rejections.Single().Message.Should().Be("DownloadMatchChanged");
            item.Item.Episodes.Should().BeEmpty();
        }

        [Test]
        public void should_reject_file_that_client_is_downloading_again()
        {
            WhenChecked();
            GivenClientItem(false, false);

            Subject.GetImportItems(new List<int> { 1 }).Single().Item.Rejections.Single().Message.Should().Be("DownloadMatchNoLongerFinished");
        }

        [Test]
        public void should_report_seeding()
        {
            GivenClientItem(true, true);

            var item = WhenReviewed();

            item.IsSeeding.Should().BeTrue();
            item.ClientName.Should().Be("qBittorrent");
        }

        [Test]
        public void should_copy_when_hardlinks_are_turned_off()
        {
            Mocker.GetMock<IConfigService>().SetupGet(s => s.CopyUsingHardlinks).Returns(false);

            WhenReviewed().CopyMode.Should().Be(DownloadCopyMode.Copy);
        }

        [Test]
        public void should_copy_when_library_is_another_mount_of_the_same_disk()
        {
            GivenMount("/media/tv", "/media/tv");

            WhenReviewed().CopyMode.Should().Be(DownloadCopyMode.Copy);
        }
    }
}
