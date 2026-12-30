using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.DownloadMatching;
using NzbDrone.Core.History;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Localization;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.MediaFiles.EpisodeImport.Manual;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.DownloadMatchingTests
{
    [TestFixture]
    [Platform(Exclude = "Win")]
    public class DownloadMatcherFixture : CoreTest<DownloadMatcher>
    {
        private const string Downloads = "/media/downloads";
        private const string Release = "Show.S01E01.720p.HDTV.x264-GRP";
        private const long Size = 1_000_000_000;

        private Series _series;
        private Series _otherSeries;
        private List<Episode> _episodes;
        private List<EpisodeHistory> _history;
        private Dictionary<string, string> _rejections;
        private CleanupScan _scan;
        private ulong _inode;

        [SetUp]
        public void Setup()
        {
            _inode = 0;
            _series = GivenSeries(1, "Show");
            _otherSeries = GivenSeries(2, "Other Show");
            _history = new List<EpisodeHistory>();
            _rejections = new Dictionary<string, string>();
            _scan = new CleanupScan { DownloadsFolder = Downloads };

            _episodes = Enumerable.Range(1, 5).Select(n => GivenEpisode(_series, 1, n))
                                  .Append(GivenEpisode(_otherSeries, 1, 1))
                                  .ToList();

            var series = new[] { _series, _otherSeries };

            Mocker.GetMock<ISeriesService>().Setup(s => s.GetAllSeries()).Returns(series.ToList());
            Mocker.GetMock<ISeriesService>().Setup(s => s.FindAllByTitle(It.IsAny<string>()))
                  .Returns<string>(t => series.Where(s => s.CleanTitle == t.CleanSeriesTitle()).ToList());
            Mocker.GetMock<ISeriesService>().Setup(s => s.FindAllByTitle(It.IsAny<string>(), It.IsAny<int>())).Returns(new List<Series>());

            Mocker.GetMock<IEpisodeService>().Setup(s => s.GetEpisodeBySeries(It.IsAny<int>()))
                  .Returns<int>(id => _episodes.Where(e => e.SeriesId == id).ToList());
            Mocker.GetMock<IEpisodeService>().Setup(s => s.FindEpisode(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()))
                  .Returns<int, int, int>((id, season, number) => _episodes.SingleOrDefault(e => e.SeriesId == id && e.SeasonNumber == season && e.EpisodeNumber == number));

            Mocker.GetMock<IHistoryService>().Setup(s => s.GetBySeries(It.IsAny<int>(), null))
                  .Returns<int, EpisodeHistoryEventType?>((id, _) => _history.Where(h => h.SeriesId == id).ToList());

            Mocker.GetMock<IManualImportService>()
                  .Setup(s => s.ReprocessItem(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<List<int>>(), It.IsAny<string>(), It.IsAny<QualityModel>(), It.IsAny<List<Language>>(), It.IsAny<int>(), It.IsAny<ReleaseType>()))
                  .Returns<string, string, int, int?, List<int>, string, QualityModel, List<Language>, int, ReleaseType>((path, downloadId, _, _, _, group, quality, _, _, _) => new ManualImportItem
                  {
                      Path = path,
                      DownloadId = downloadId,
                      ReleaseGroup = group,
                      Quality = quality,
                      Rejections = _rejections.TryGetValue(path, out var message) ? new[] { new ImportRejection(ImportRejectionReason.Sample, message) } : Array.Empty<ImportRejection>()
                  });

            Mocker.GetMock<ILocalizationService>()
                  .Setup(s => s.GetLocalizedString(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>()))
                  .Returns<string, Dictionary<string, object>>((key, _) => key);

            Mocker.SetConstant<IParsingService>(Mocker.Resolve<ParsingService>());
            Mocker.SetConstant<IYearSeasonEpisodeMatcher>(Mocker.Resolve<YearSeasonEpisodeMatcher>());
        }

        private static Series GivenSeries(int id, string title)
        {
            return new Series
            {
                Id = id,
                Title = title,
                CleanTitle = title.CleanSeriesTitle(),
                Path = $"/media/tv/{title}",
                SeriesType = SeriesTypes.Standard,
                Seasons = new List<Season> { new() { SeasonNumber = 1 } }
            };
        }

        private static Episode GivenEpisode(Series series, int season, int number)
        {
            return new Episode
            {
                Id = (series.Id * 100) + number,
                SeriesId = series.Id,
                Series = series,
                SeasonNumber = season,
                EpisodeNumber = number,
                Title = $"Title {number}",
                Monitored = true
            };
        }

        private void GivenGrab(string title, string downloadId, long size, params int[] numbers)
        {
            foreach (var number in numbers)
            {
                GivenHistory(EpisodeHistoryEventType.Grabbed, title, downloadId, number, DateTime.UtcNow.AddDays(-2), size);
            }
        }

        private void GivenHistory(EpisodeHistoryEventType type, string title, string downloadId, int number, DateTime date, long size = 0)
        {
            _history.Add(new EpisodeHistory
            {
                Id = _history.Count + 1,
                EventType = type,
                SeriesId = _series.Id,
                EpisodeId = 100 + number,
                SourceTitle = title,
                DownloadId = downloadId,
                Date = date,
                Quality = new QualityModel(Quality.HDTV720p),
                Languages = new List<Language> { Language.English },
                Data = new Dictionary<string, string> { { "size", size.ToString() }, { "releaseGroup", "GRP" } }
            });
        }

        private CleanupDownload GivenDownload(string name, params (string Path, long Size)[] files)
        {
            var download = new CleanupDownload { Id = name, Path = $"{Downloads}/{name}" };

            foreach (var (path, size) in files)
            {
                var fullPath = path == null ? download.Path : $"{download.Path}/{path}";

                download.Files.Add(new CleanupFile
                {
                    Path = fullPath,
                    RelativePath = path ?? name,
                    Size = size,
                    Status = CleanupFileTypes.IsIncomplete(fullPath) ? CleanupFileStatus.Incomplete :
                             CleanupFileTypes.IsArchive(fullPath) ? CleanupFileStatus.Archive : CleanupFileStatus.NotInLibrary,
                    Identity = new FileIdentity(1, ++_inode, 1, size, 1, 1, FileIdentityType.File)
                });
            }

            _scan.Downloads.Add(download);

            return download;
        }

        private CleanupClientItem GivenClientItem(CleanupDownload download, string downloadId, bool isFinished = true)
        {
            var item = new CleanupClientItem { ClientName = "qBittorrent", DownloadId = downloadId, IsFinished = isFinished, IsOwn = true, Paths = new List<string> { "/remote" } };

            _scan.Client.Items.Add(item);

            if (download != null)
            {
                download.ClientItem = item;
            }

            return item;
        }

        private Dictionary<int, EpisodeDownloadMatch> WhenMatched()
        {
            return Subject.Match(_scan, _ => { });
        }

        private EpisodeDownloadMatch WhenMatched(int number)
        {
            return WhenMatched()[100 + number];
        }

        private static void ShouldBe(EpisodeDownloadMatch match, DownloadMatchState state, DownloadMatchConfidence confidence, params string[] cautions)
        {
            match.State.Should().Be(state);
            match.Files.Should().OnlyContain(f => f.Confidence == confidence);
            match.Files.First().Cautions.Should().BeEquivalentTo(cautions);
        }

        [Test]
        public void should_be_certain_when_client_has_the_grabbed_torrent_even_when_the_names_say_nothing()
        {
            GivenGrab("Some.Indexer.Title", "HASH", Size, 1);
            GivenClientItem(GivenDownload("abc", ("xyz.mkv", Size)), "hash");

            var match = WhenMatched(1);

            ShouldBe(match, DownloadMatchState.Ready, DownloadMatchConfidence.Certain);
            match.Files.Single().Evidence.Should().Be("DownloadMatchEvidenceClient");
            match.Files.Single().RelativePath.Should().Be("abc/xyz.mkv");
        }

        [TestCase("Show.S01E01.720p.HDTV.x264-GRP", "whatever.mkv")]
        [TestCase("show s01e01 720p hdtv x264 grp", "whatever.mkv")]
        [TestCase("complete", "Show.S01E01.720p.HDTV.x264-GRP.mkv")]
        [TestCase("complete", "Show.S01E01.720p.HDTV.x264-GRP/whatever.mkv")]
        public void should_be_certain_when_name_is_the_grabbed_release(string folder, string file)
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(folder, (file, Size));

            var match = WhenMatched(1);

            ShouldBe(match, DownloadMatchState.Ready, DownloadMatchConfidence.Certain);
            match.Files.Single().Evidence.Should().Be("DownloadMatchEvidenceRelease");
        }

        [Test]
        public void should_find_single_file_without_a_folder()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release + ".mkv", (null, Size));

            ShouldBe(WhenMatched(1), DownloadMatchState.Ready, DownloadMatchConfidence.Certain);
        }

        [Test]
        public void should_only_be_likely_when_only_the_file_name_matches()
        {
            GivenDownload("Show.S01E02.1080p.WEB-DL", ("Show.S01E02.1080p.WEB-DL.mkv", Size));

            var match = WhenMatched(2);

            ShouldBe(match, DownloadMatchState.Ready, DownloadMatchConfidence.Likely);
            match.Files.Single().Evidence.Should().Be("DownloadMatchEvidenceName");
            WhenMatched(1).State.Should().Be(DownloadMatchState.NotFound);
        }

        [Test]
        public void should_match_each_file_of_a_season_pack_to_its_own_episode()
        {
            GivenGrab("Show.S01.720p.HDTV.x264-GRP", "HASH", Size * 3, 1, 2, 3, 4, 5);
            GivenDownload("Show.S01.720p.HDTV.x264-GRP", ("Show.S01E01.mkv", Size), ("Show.S01E02.mkv", Size), ("Show.S01E03E04.mkv", Size));

            var matches = WhenMatched();

            foreach (var number in new[] { 1, 2, 3, 4 })
            {
                ShouldBe(matches[100 + number], DownloadMatchState.Ready, DownloadMatchConfidence.Certain);
            }

            matches[103].Files.Single().Path.Should().EndWith("Show.S01E03E04.mkv");
            matches[104].Files.Single().Should().BeSameAs(matches[103].Files.Single());
            matches[105].State.Should().Be(DownloadMatchState.Blocked);
            matches[105].Message.Should().Be("DownloadMatchReleaseOtherEpisodes");
        }

        [Test]
        public void should_not_guess_which_file_of_a_season_pack_is_the_episode()
        {
            GivenGrab("Show.S01.720p.HDTV.x264-GRP", "HASH", Size, 1, 2);
            GivenDownload("Show.S01.720p.HDTV.x264-GRP", ("a.mkv", Size));

            var match = WhenMatched(1);

            match.State.Should().Be(DownloadMatchState.Blocked);
            match.Files.Should().BeEmpty();
        }

        [Test]
        public void should_be_uncertain_when_two_different_files_fit()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, (Release + ".mkv", Size));
            GivenDownload("Show.S01E01.1080p.WEB-DL", ("Show.S01E01.1080p.WEB-DL.mkv", Size * 2));

            var match = WhenMatched(1);

            match.State.Should().Be(DownloadMatchState.Possible);
            match.Files.Should().HaveCount(2);
            match.Files.Should().OnlyContain(f => f.Confidence == DownloadMatchConfidence.Uncertain && f.Cautions.Contains("DownloadMatchCautionSeveralFiles"));
        }

        [Test]
        public void should_stay_certain_when_the_other_file_is_a_hardlink_to_the_same_data()
        {
            GivenGrab(Release, "HASH", Size, 1);
            var first = GivenDownload(Release, (Release + ".mkv", Size));
            var second = GivenDownload("copy", (Release + ".mkv", Size));
            second.Files.Single().Identity = first.Files.Single().Identity;

            ShouldBe(WhenMatched(1), DownloadMatchState.Ready, DownloadMatchConfidence.Certain);
        }

        [Test]
        public void should_be_uncertain_when_file_is_another_episode_than_was_grabbed()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, ("Show.S01E02.mkv", Size));

            var matches = WhenMatched();

            ShouldBe(matches[102], DownloadMatchState.Possible, DownloadMatchConfidence.Uncertain, "DownloadMatchCautionOtherEpisode");
            matches[101].State.Should().Be(DownloadMatchState.Blocked);
        }

        [Test]
        public void should_be_uncertain_when_name_fits_several_series()
        {
            _otherSeries.CleanTitle = _series.CleanTitle;
            GivenDownload("Show.S01E01.720p", ("Show.S01E01.720p.mkv", Size));

            ShouldBe(WhenMatched(1), DownloadMatchState.Possible, DownloadMatchConfidence.Uncertain, "DownloadMatchCautionSeveralSeries");
        }

        [Test]
        public void should_ignore_samples_next_to_the_episode()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, (Release + ".mkv", Size), ("Sample/show.s01e01.sample.mkv", 20_000_000));

            var match = WhenMatched(1);

            ShouldBe(match, DownloadMatchState.Ready, DownloadMatchConfidence.Certain);
            match.Files.Should().ContainSingle(f => f.Path.EndsWith(Release + ".mkv"));
        }

        [Test]
        public void should_be_uncertain_when_only_a_sample_is_there()
        {
            GivenDownload("Show.S01E01.720p", ("show.s01e01.720p-sample.mkv", 20_000_000));

            ShouldBe(WhenMatched(1), DownloadMatchState.Possible, DownloadMatchConfidence.Uncertain, "DownloadMatchCautionSample");
        }

        [Test]
        public void should_be_blocked_with_the_reason_when_the_import_checks_reject_it()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, (Release + ".mkv", Size));
            _rejections[$"{Downloads}/{Release}/{Release}.mkv"] = "Sample";

            var match = WhenMatched(1);

            match.State.Should().Be(DownloadMatchState.Blocked);
            match.Files.Single().Rejections.Should().Equal("Sample");
        }

        [TestCase(".!qB")]
        [TestCase(".part")]
        public void should_not_offer_unfinished_files(string suffix)
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, (Release + ".mkv" + suffix, Size));

            WhenMatched(1).State.Should().Be(DownloadMatchState.InProgress);
            ShouldNotHaveCheckedFile();
        }

        [Test]
        public void should_not_offer_a_complete_looking_file_of_an_unfinished_torrent()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenClientItem(GivenDownload(Release, (Release + ".mkv", Size)), "HASH", false);

            WhenMatched(1).State.Should().Be(DownloadMatchState.InProgress);
            ShouldNotHaveCheckedFile();
        }

        [TestCase("incomplete", null)]
        [TestCase(".incomplete", null)]
        [TestCase("temp", "/media/downloads/temp")]
        public void should_not_offer_files_in_the_incomplete_folder(string folder, string clientFolder)
        {
            if (clientFolder != null)
            {
                _scan.Client.IncompleteFolders.Add(clientFolder);
            }

            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(folder, ($"{Release}/{Release}.mkv", Size), ("Show.S01E02.720p.mkv", Size));

            var matches = WhenMatched();

            matches[101].State.Should().Be(DownloadMatchState.InProgress);
            matches[102].State.Should().Be(DownloadMatchState.InProgress);
            ShouldNotHaveCheckedFile();
        }

        [Test]
        public void should_not_offer_what_is_about_to_be_imported()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenClientItem(GivenDownload(Release, (Release + ".mkv", Size)), "HASH");
            Mocker.GetMock<ITrackedDownloadService>().Setup(s => s.Find("HASH")).Returns(new TrackedDownload { State = TrackedDownloadState.ImportPending });

            WhenMatched(1).State.Should().Be(DownloadMatchState.InProgress);
            ShouldNotHaveCheckedFile();
        }

        [Test]
        public void should_say_when_torrent_is_unfinished_and_nothing_is_on_disk()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenClientItem(null, "HASH", false);

            var match = WhenMatched(1);

            match.State.Should().Be(DownloadMatchState.InProgress);
            match.Message.Should().Be("DownloadMatchClientNotFinished");
        }

        [Test]
        public void should_say_when_client_has_it_somewhere_that_cannot_be_found()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenClientItem(null, "HASH");

            var match = WhenMatched(1);

            match.State.Should().Be(DownloadMatchState.NotFound);
            match.Message.Should().Be("DownloadMatchClientHasIt");
        }

        [Test]
        public void should_only_be_likely_when_smaller_than_what_was_grabbed()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, (Release + ".mkv", Size / 2));

            ShouldBe(WhenMatched(1), DownloadMatchState.Ready, DownloadMatchConfidence.Likely, "DownloadMatchCautionSmaller");
        }

        [Test]
        public void should_only_be_likely_when_client_could_not_be_asked()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, (Release + ".mkv", Size)).Reasons.Add(new CleanupReasonDetail { Reason = CleanupReason.ClientUnavailable });

            ShouldBe(WhenMatched(1), DownloadMatchState.Ready, DownloadMatchConfidence.Likely, "DownloadMatchCautionMaybeUnfinished");
        }

        [Test]
        public void should_only_be_likely_when_the_grabbed_size_is_unknown()
        {
            GivenGrab(Release, "HASH", 0, 1);
            GivenDownload(Release, (Release + ".mkv", Size));

            ShouldBe(WhenMatched(1), DownloadMatchState.Ready, DownloadMatchConfidence.Likely, "DownloadMatchCautionMaybeUnfinished");
        }

        [Test]
        public void should_be_uncertain_when_another_app_has_it()
        {
            var download = GivenDownload("Show.S01E01.720p", ("Show.S01E01.720p.mkv", Size));
            GivenClientItem(download, "OTHER");
            download.Reasons.Add(new CleanupReasonDetail { Reason = CleanupReason.OtherCategory });

            ShouldBe(WhenMatched(1), DownloadMatchState.Possible, DownloadMatchConfidence.Uncertain, "DownloadMatchCautionOtherCategory");
        }

        [Test]
        public void should_be_uncertain_when_download_was_marked_as_failed()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenHistory(EpisodeHistoryEventType.DownloadFailed, Release, "HASH", 1, DateTime.UtcNow.AddDays(-1));
            GivenDownload(Release, (Release + ".mkv", Size));

            ShouldBe(WhenMatched(1), DownloadMatchState.Possible, DownloadMatchConfidence.Uncertain, "DownloadMatchCautionFailed");
        }

        [Test]
        public void should_only_be_likely_when_it_was_imported_and_removed_since()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenHistory(EpisodeHistoryEventType.DownloadFolderImported, Release, "HASH", 1, DateTime.UtcNow.AddDays(-1));
            GivenDownload(Release, (Release + ".mkv", Size));

            ShouldBe(WhenMatched(1), DownloadMatchState.Ready, DownloadMatchConfidence.Likely, "DownloadMatchCautionImportedBefore");
        }

        [Test]
        public void should_be_uncertain_when_file_is_also_for_an_episode_with_a_file()
        {
            _episodes[1].EpisodeFileId = 5;
            GivenGrab("Show.S01E01E02.720p-GRP", "HASH", Size, 1, 2);
            GivenDownload("Show.S01E01E02.720p-GRP", ("Show.S01E01E02.720p-GRP.mkv", Size));

            var matches = WhenMatched();

            ShouldBe(matches[101], DownloadMatchState.Possible, DownloadMatchConfidence.Uncertain, "DownloadMatchCautionHasFile");
            matches.Should().NotContainKey(102);
        }

        [Test]
        public void should_not_offer_files_that_are_hardlinked_to_the_library()
        {
            GivenGrab(Release, "HASH", Size, 1);
            var file = GivenDownload(Release, (Release + ".mkv", Size)).Files.Single();
            file.Status = CleanupFileStatus.Linked;
            file.LibraryPath = "/media/tv/Show/a.mkv";

            var match = WhenMatched(1);

            match.State.Should().Be(DownloadMatchState.InLibrary);
            match.Files.Single().LibraryPath.Should().Be("/media/tv/Show/a.mkv");
            ShouldNotHaveCheckedFile();
        }

        [Test]
        public void should_not_offer_files_that_are_copied_to_the_library()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, (Release + ".mkv", Size));
            Mocker.GetMock<ICleanupScanner>().Setup(s => s.FindCopy(It.IsAny<CleanupFile>())).Returns("/media/tv/Show/a.mkv");

            WhenMatched(1).State.Should().Be(DownloadMatchState.InLibrary);
        }

        [Test]
        public void should_leave_out_episodes_with_a_file()
        {
            _episodes[0].EpisodeFileId = 5;
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, (Release + ".mkv", Size));

            WhenMatched().Should().NotContainKey(101);
        }

        [Test]
        public void should_say_when_release_is_still_packed()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, ("a.rar", Size), ("a.nfo", 10));

            var match = WhenMatched(1);

            match.State.Should().Be(DownloadMatchState.Blocked);
            match.Message.Should().Be("DownloadMatchReleasePacked");
        }

        [Test]
        public void should_not_match_a_season_without_an_episode_number()
        {
            GivenDownload("Show.S01.720p", ("Show.S01.720p.mkv", Size));

            WhenMatched().Values.Should().OnlyContain(m => m.State == DownloadMatchState.NotFound);
        }

        [Test]
        public void should_match_seasons_numbered_by_year()
        {
            _series.Seasons = new List<Season> { new() { SeasonNumber = 2003 }, new() { SeasonNumber = 2004 } };
            _episodes = new List<Episode> { GivenEpisode(_series, 2004, 1) };
            GivenDownload("Season 2 - 2004", ("Show S02E01.mkv", Size));

            ShouldBe(WhenMatched(1), DownloadMatchState.Ready, DownloadMatchConfidence.Likely);
        }

        [Test]
        public void should_use_what_was_grabbed_when_the_file_name_says_nothing()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenDownload(Release, ("xyz.mkv", Size));

            var item = Subject.GetImportItem(WhenMatched(1).Files.Single());

            item.Quality.Quality.Should().Be(Quality.HDTV720p);
            item.ReleaseGroup.Should().Be("GRP");
            item.RelativePath.Should().Be($"{Release}/xyz.mkv");
            item.FolderName.Should().Be(Release);
            item.DownloadId.Should().BeNull();
        }

        [Test]
        public void should_import_as_the_tracked_download_when_it_is_still_in_the_queue()
        {
            GivenGrab(Release, "HASH", Size, 1);
            GivenClientItem(GivenDownload(Release, (Release + ".mkv", Size)), "HASH");
            Mocker.GetMock<ITrackedDownloadService>().Setup(s => s.Find("HASH")).Returns(new TrackedDownload
            {
                State = TrackedDownloadState.ImportBlocked,
                DownloadItem = new DownloadClientItem { DownloadId = "HASH" },
                ImportItem = new DownloadClientItem { DownloadId = "HASH" }
            });

            Subject.GetImportItem(WhenMatched(1).Files.Single()).DownloadId.Should().Be("HASH");
        }

        private void ShouldNotHaveCheckedFile()
        {
            Mocker.GetMock<IManualImportService>()
                  .Verify(s => s.ReprocessItem(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<List<int>>(), It.IsAny<string>(), It.IsAny<QualityModel>(), It.IsAny<List<Language>>(), It.IsAny<int>(), It.IsAny<ReleaseType>()), Times.Never());
        }
    }
}
