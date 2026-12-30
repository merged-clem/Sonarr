using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Serializer;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DataAugmentation.Scene;
using NzbDrone.Core.Download;
using NzbDrone.Core.Extras.Files;
using NzbDrone.Core.Extras.Subtitles;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.MediaFiles.EpisodeImport.Aggregation;
using NzbDrone.Core.MediaFiles.EpisodeImport.Aggregation.Aggregators;
using NzbDrone.Core.MediaFiles.EpisodeImport.Aggregation.Aggregators.Augmenters.Quality;
using NzbDrone.Core.MediaFiles.EpisodeImport.Manual;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.MediaFiles.EpisodeImport
{
    [TestFixture]
    public class YearSeasonImportFixture : CoreTest
    {
        private const string FileName = "Mythbusters S06E12 Phone Book Fiction - Blackpowder Shark.mkv";

        private Series _series;
        private List<Episode> _episodes;
        private List<ImportDecision> _imported;
        private string _seasonFolder;
        private string _file;
        private string _outsideFile;

        [SetUp]
        public void Setup()
        {
            _episodes = Json.Deserialize<List<Episode>>(ReadAllText("Files/year_season_episodes.json"));

            for (var i = 0; i < _episodes.Count; i++)
            {
                _episodes[i].Id = i + 1;
                _episodes[i].SeriesId = 1;
                _episodes[i].AirDateUtc = new DateTime(2008, 1, 1);
            }

            // Series folder has to exist for the Manage Episodes list
            _series = new Series
            {
                Id = 1,
                Title = "MythBusters",
                CleanTitle = "mythbusters",
                Path = Path.Combine(TempFolder, "MythBusters (2003)"),
                SeriesType = SeriesTypes.Standard,
                SeasonType = SeasonType.Official,
                Year = 2003,
                QualityProfile = new QualityProfile { Items = Qualities.QualityFixture.GetDefaultQualities() },
                Seasons = _episodes.Select(e => e.SeasonNumber).Distinct().Select(s => new Season { SeasonNumber = s }).ToList()
            };

            Directory.CreateDirectory(_series.Path);

            _seasonFolder = Path.Combine(_series.Path, "Season 06 - 2008");
            _file = Path.Combine(_seasonFolder, FileName);
            _outsideFile = Path.Combine(TempFolder, "Files", "Season 06 - 2008", FileName);
            _imported = new List<ImportDecision>();

            var episodeService = Mocker.GetMock<IEpisodeService>();

            episodeService.Setup(s => s.FindEpisode(1, It.IsAny<int>(), It.IsAny<int>()))
                          .Returns<int, int, int>((_, s, e) => _episodes.SingleOrDefault(x => x.SeasonNumber == s && x.EpisodeNumber == e));
            episodeService.Setup(s => s.GetEpisodeBySeries(1)).Returns(() => _episodes);
            episodeService.Setup(s => s.GetEpisodesBySeason(1, It.IsAny<int>())).Returns<int, int>((_, s) => _episodes.Where(e => e.SeasonNumber == s).ToList());
            episodeService.Setup(s => s.GetEpisodes(It.IsAny<IEnumerable<int>>())).Returns<IEnumerable<int>>(ids => _episodes.Where(e => ids.Contains(e.Id)).ToList());

            Mocker.GetMock<ISeriesService>().Setup(s => s.GetSeries(1)).Returns(_series);
            Mocker.GetMock<ISeriesService>().Setup(s => s.FindAllByTitle(It.IsAny<string>())).Returns(new List<Series> { _series });

            Mocker.GetMock<ISceneMappingService>()
                  .Setup(s => s.FindSceneMappings(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<IEnumerable<int>>()))
                  .Returns(new Dictionary<int, SceneMapping>());

            Mocker.GetMock<IConfigService>().SetupGet(s => s.DownloadClientWorkingFolders).Returns("_UNPACK_|_FAILED_");

            Mocker.GetMock<IMediaFileService>().Setup(s => s.GetFilesBySeries(1)).Returns(new List<EpisodeFile>());
            Mocker.GetMock<IMediaFileService>()
                  .Setup(s => s.FilterExistingFiles(It.IsAny<List<string>>(), It.IsAny<Series>()))
                  .Returns<List<string>, Series>((f, _) => f);

            Mocker.GetMock<IDetectSample>().Setup(s => s.IsSample(It.IsAny<Series>(), It.IsAny<string>(), It.IsAny<bool>())).Returns(DetectSampleResult.NotSample);
            Mocker.GetMock<IDetectSample>().Setup(s => s.IsSample(It.IsAny<LocalEpisode>())).Returns(DetectSampleResult.NotSample);

            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFileSize(It.IsAny<string>())).Returns(1000000000);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FolderExists(It.IsAny<string>())).Returns<string>(p => !Path.HasExtension(p));
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FileExists(It.IsAny<string>())).Returns<string>(Path.HasExtension);

            Mocker.GetMock<IImportApprovedEpisodes>()
                  .Setup(s => s.Import(It.IsAny<List<ImportDecision>>(), It.IsAny<bool>(), It.IsAny<DownloadClientItem>(), It.IsAny<ImportMode>()))
                  .Callback<List<ImportDecision>, bool, DownloadClientItem, ImportMode>((d, _, _, _) => _imported.AddRange(d))
                  .Returns(new List<ImportResult>());

            Mocker.SetConstant<IYearSeasonEpisodeMatcher>(Mocker.Resolve<YearSeasonEpisodeMatcher>());
            Mocker.SetConstant<IParsingService>(Mocker.Resolve<ParsingService>());
            Mocker.SetConstant<IEnumerable<IAugmentQuality>>(new IAugmentQuality[] { Mocker.Resolve<AugmentQualityFromFileName>() });
            Mocker.SetConstant<IEnumerable<IAggregateLocalEpisode>>(new IAggregateLocalEpisode[]
            {
                Mocker.Resolve<AggregateEpisodes>(),
                Mocker.Resolve<AggregateQuality>(),
                Mocker.Resolve<AggregateReleaseGroup>()
            });
            Mocker.SetConstant<IAggregationService>(Mocker.Resolve<AggregationService>());

            // Every specification, so one that compares the parsed season with the matched episode can't be missed
            Mocker.SetConstant<IEnumerable<IImportDecisionEngineSpecification>>(typeof(IImportDecisionEngineSpecification).Assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(IImportDecisionEngineSpecification).IsAssignableFrom(t))
                .Select(t => (IImportDecisionEngineSpecification)typeof(NzbDrone.Test.Common.AutoMoq.AutoMoqer).GetMethod("Resolve").MakeGenericMethod(t).Invoke(Mocker, null))
                .ToArray());

            Mocker.SetConstant<IMakeImportDecision>(Mocker.Resolve<ImportDecisionMaker>());
            Mocker.SetConstant<IDiskScanService>(Mocker.Resolve<DiskScanService>());
        }

        private void GivenFiles(params string[] files)
        {
            Mocker.GetMock<IDiskProvider>()
                  .Setup(s => s.GetFiles(It.IsAny<string>(), It.IsAny<bool>()))
                  .Returns<string, bool>((folder, _) => files.Where(f => f.StartsWith(folder)).ToArray());
        }

        private static void ShouldBeEpisode12(ManualImportItem item)
        {
            item.SeasonNumber.Should().Be(2008);
            item.Episodes.Should().ContainSingle(e => e.SeasonNumber == 2008 && e.EpisodeNumber == 12);
            item.Rejections.Should().BeEmpty();
            item.ReleaseGroup.Should().BeNull();
        }

        [Test]
        public void rescan_should_accept_file_with_all_specifications()
        {
            GivenFiles(_file);

            Mocker.Resolve<IDiskScanService>().Scan(_series);

            var decision = _imported.Should().ContainSingle().Subject;

            decision.Rejections.Should().BeEmpty();
            decision.LocalEpisode.Episodes.Should().ContainSingle(e => e.SeasonNumber == 2008 && e.EpisodeNumber == 12);
            decision.LocalEpisode.ReleaseGroup.Should().BeNull();
            decision.LocalEpisode.ToEpisodeFile().SeasonNumber.Should().Be(2008);
        }

        [Test]
        public void rescan_should_leave_file_unmatched_without_confirmation()
        {
            GivenFiles(Path.Combine(_series.Path, "Season 06", FileName));

            Mocker.Resolve<IDiskScanService>().Scan(_series);

            _imported.Should().ContainSingle().Which.Rejections.Should().ContainSingle(r => r.Reason == ImportRejectionReason.InvalidSeasonOrEpisode);
        }

        [Test]
        public void rescan_should_not_use_fallback_for_series_numbered_normally()
        {
            _episodes = Enumerable.Range(1, 7).SelectMany(s => Enumerable.Range(1, 11).Select(e => new Episode { Id = (s * 100) + e, SeriesId = 1, SeasonNumber = s, EpisodeNumber = e, Title = "Phone Book Fiction" })).ToList();
            _series.Seasons = Enumerable.Range(1, 7).Select(s => new Season { SeasonNumber = s }).ToList();

            GivenFiles(_file, Path.Combine(_seasonFolder, "Mythbusters S06E05.mkv"));

            Mocker.Resolve<IDiskScanService>().Scan(_series);

            _imported.Should().HaveCount(2);
            _imported[0].LocalEpisode.Episodes.Should().BeEmpty();
            _imported[1].LocalEpisode.Episodes.Should().ContainSingle(e => e.SeasonNumber == 6 && e.EpisodeNumber == 5);
        }

        [Test]
        public void rescan_should_still_match_year_numbered_file_normally()
        {
            GivenFiles(Path.Combine(_series.Path, "Season 2008", "MythBusters - S2008E12 - Phone Book Friction.mkv"));

            Mocker.Resolve<IDiskScanService>().Scan(_series);

            _imported.Should().ContainSingle().Which.LocalEpisode.Episodes.Should().ContainSingle(e => e.SeasonNumber == 2008 && e.EpisodeNumber == 12);
        }

        [Test]
        public void manage_episodes_should_list_matched_episodes_for_unmapped_file()
        {
            var unmatched = Path.Combine(_series.Path, "Season 06", FileName);
            GivenFiles(_file, unmatched);

            var items = Mocker.Resolve<ManualImportService>().GetMediaFiles(1, null);

            ShouldBeEpisode12(items.Single(i => i.Path == _file));
            items.Single(i => i.Path == _file).Quality.Quality.Should().NotBe(Quality.Unknown);

            items.Single(i => i.Path == unmatched).SeasonNumber.Should().BeNull();
            items.Single(i => i.Path == unmatched).Episodes.Should().BeEmpty();
            items.Single(i => i.Path == unmatched).Quality.Quality.Should().Be(Quality.Unknown);
        }

        [TestCase(null)]
        [TestCase(2008)]
        public void reprocessing_should_fill_in_episodes(int? seasonNumber)
        {
            ShouldBeEpisode12(Reprocess(_file, seasonNumber));
        }

        [Test]
        public void reprocessing_should_not_override_selected_season()
        {
            var item = Reprocess(_file, 2010);

            item.Episodes.Should().BeNullOrEmpty();
            item.Rejections.Should().ContainSingle(r => r.Reason == ImportRejectionReason.NoEpisodes);
        }

        private ManualImportItem Reprocess(string path, int? seasonNumber)
        {
            return Mocker.Resolve<ManualImportService>()
                         .ReprocessItem(path, null, 1, seasonNumber, new List<int>(), null, new QualityModel(), new List<Language> { Language.Unknown }, 0, ReleaseType.Unknown);
        }

        [Test]
        public void manual_import_should_match_untracked_files_on_disk()
        {
            GivenFiles(_file, _outsideFile);

            var subject = Mocker.Resolve<ManualImportService>();

            ShouldBeEpisode12(subject.GetMediaFiles(_seasonFolder, null, 1, true).Single());
            ShouldBeEpisode12(subject.GetMediaFiles(_file, null, null, true).Single());
            ShouldBeEpisode12(subject.GetMediaFiles(Path.GetDirectoryName(_outsideFile), null, 1, true).Single());
            ShouldBeEpisode12(subject.GetMediaFiles(_outsideFile, null, null, true).Single());
        }

        [Test]
        public void downloads_should_not_use_fallback()
        {
            GivenFiles(_outsideFile);

            var downloadClientItem = new DownloadClientItem { DownloadId = "abc", Title = "Mythbusters.S06E12.Phone.Book.Friction.720p.HDTV.x264-GRP" };
            var subject = Mocker.Resolve<DownloadedEpisodesImportService>();

            // With and without a download client item, scripts can trigger an import without one
            subject.ProcessPath(_outsideFile, ImportMode.Auto, _series, downloadClientItem);
            subject.ProcessPath(_outsideFile, ImportMode.Auto, _series);
            subject.ProcessPath(Path.GetDirectoryName(_outsideFile), ImportMode.Auto, _series);

            _imported.Should().HaveCount(3);
            _imported.Should().OnlyContain(d => d.LocalEpisode.Episodes.Empty() && d.Rejections.Any());
        }

        [Test]
        public void release_should_not_use_fallback()
        {
            var parsed = Parser.Parser.ParseTitle("Mythbusters.S06E12.Phone.Book.Friction.720p.HDTV.x264-GRP");

            Mocker.Resolve<IParsingService>().Map(parsed, _series).Episodes.Should().BeEmpty();
        }

        [Test]
        public void subtitle_next_to_matched_file_should_match_same_episode()
        {
            _episodes.Single(e => e.SeasonNumber == 2008 && e.EpisodeNumber == 12).EpisodeFileId = 7;

            Mocker.GetMock<IExtraFileService<SubtitleFile>>().Setup(s => s.GetFilesBySeries(1)).Returns(new List<SubtitleFile>());

            var subtitles = Mocker.Resolve<ExistingSubtitleImporter>()
                                  .ProcessFiles(_series, new List<string> { Path.ChangeExtension(_file, ".srt") }, new List<string>(), null)
                                  .ToList();

            subtitles.Should().ContainSingle(s => s.EpisodeFileId == 7 && s.SeasonNumber == 2008);
        }

        [TestCase("Season 06 - 2008/Mythbusters S06E16 - Beer Goggles - Stone Cold Sober - Hwacha.mkv")]
        [TestCase("Season 06 - 2008/Mythbusters S06E20 Viewer Special Threequel.mkv")]
        [TestCase("Season 07 - 2009/MythBusters S07E03 Banana Slip - Double Dip.avi")]
        public void folder_year_should_not_be_parsed_as_release_group(string path)
        {
            ReleaseGroupParser.ParseReleaseGroup(Path.Combine(_series.Path, path)).Should().BeNull();
            Parser.Parser.ParsePath(Path.Combine(_series.Path, path)).ReleaseGroup.Should().BeNull();
        }
    }
}
