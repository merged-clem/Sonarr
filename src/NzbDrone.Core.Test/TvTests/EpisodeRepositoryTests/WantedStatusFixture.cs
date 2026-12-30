using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.History;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Queue;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests.EpisodeRepositoryTests
{
    [TestFixture]
    public class WantedStatusFixture : DbTest<EpisodeRepository, Episode>
    {
        private static readonly DateTime AirDate = new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private readonly List<QualitiesBelowCutoff> _qualitiesBelowCutoff =
        [
            new QualitiesBelowCutoff(1, Quality.All.Select(q => q.Id)),
            new QualitiesBelowCutoff(2, Quality.All.Select(q => q.Id))
        ];

        private readonly List<Queue.Queue> _queue = [];

        private List<Series> _series;
        private int _episodeNumber;

        [SetUp]
        public void Setup()
        {
            _queue.Clear();
            _episodeNumber = 0;
            _series = new[] { "alpha", "beta" }.Select((title, index) => Db.Insert(Builder<Series>.CreateNew()
                .With(s => s.Id = 0)
                .With(s => s.Title = title)
                .With(s => s.CleanTitle = title)
                .With(s => s.SortTitle = title)
                .With(s => s.TitleSlug = title)
                .With(s => s.TvdbId = RandomNumber)
                .With(s => s.Runtime = 30)
                .With(s => s.QualityProfileId = index + 1)
                .With(s => s.Monitored = true)
                .Build())).ToList();
        }

        private Episode GivenEpisode(bool monitored = true, Quality quality = null)
        {
            var number = ++_episodeNumber;
            var series = _series[number % 2];

            var fileId = quality == null
                ? 0
                : Db.Insert(new EpisodeFile
                {
                    SeriesId = series.Id,
                    SeasonNumber = 1,
                    RelativePath = $"{number}",
                    Quality = new QualityModel(quality),
                    Languages = [Language.English]
                }).Id;

            return Db.Insert(new Episode
            {
                SeriesId = series.Id,
                SeasonNumber = 1,
                EpisodeNumber = number,
                Title = $"Episode {number}",
                AirDateUtc = AirDate,
                Monitored = monitored,
                EpisodeFileId = fileId
            });
        }

        private void GivenHistory(Episode episode, params EpisodeHistoryEventType[] eventTypes)
        {
            for (var i = 0; i < eventTypes.Length; i++)
            {
                Db.Insert(new EpisodeHistory
                {
                    EpisodeId = episode.Id,
                    SeriesId = episode.SeriesId,
                    SourceTitle = "Release",
                    Quality = new QualityModel(Quality.SDTV),
                    Languages = [Language.English],
                    Date = AirDate.AddDays(i),
                    EventType = eventTypes[i]
                });
            }
        }

        private void GivenQueued(Episode episode, QueueStatus status, TrackedDownloadState? state = null, TrackedDownloadStatus? trackedStatus = null)
        {
            _queue.Add(new Queue.Queue { Status = status, TrackedDownloadState = state, TrackedDownloadStatus = trackedStatus, Episodes = [episode] });
        }

        private List<Episode> Get(bool hasFiles, SortDirection direction = SortDirection.Ascending, int page = 1, int pageSize = 1000, params EpisodeDisplayStatus[] filter)
        {
            var spec = new PagingSpec<Episode> { Page = page, PageSize = pageSize, SortKey = "status", SortDirection = direction };
            var query = new EpisodeStatusQuery(_queue, filter.ToList());

            var result = hasFiles
                ? Subject.EpisodesWhereCutoffUnmet(spec, _qualitiesBelowCutoff, true, null, null, query)
                : Subject.EpisodesWithoutFiles(spec, true, null, query);

            if (pageSize == 1000)
            {
                result.TotalRecords.Should().Be(result.Records.Count);
            }

            return result.Records;
        }

        private EpisodeDisplayStatus? StatusOf(Episode episode, bool hasFiles = false)
        {
            return Get(hasFiles).Single(e => e.Id == episode.Id).DisplayStatus;
        }

        private void GivenEveryMissingStatus()
        {
            // Mixed on purpose, so rows of a status are never next to each other by themselves
            for (var i = 0; i < 3; i++)
            {
                GivenEpisode();
                GivenHistory(GivenEpisode(), EpisodeHistoryEventType.Grabbed);
                GivenEpisode(false);
                GivenHistory(GivenEpisode(), EpisodeHistoryEventType.Grabbed, EpisodeHistoryEventType.DownloadFailed);
                GivenHistory(GivenEpisode(false), EpisodeHistoryEventType.Grabbed);
                GivenEveryQueueStatus(null);
            }
        }

        private void GivenEveryQueueStatus(Quality quality)
        {
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Completed, TrackedDownloadState.ImportPending, TrackedDownloadStatus.Warning);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Completed, TrackedDownloadState.ImportPending);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Completed, TrackedDownloadState.ImportBlocked);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Completed, TrackedDownloadState.Importing);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Completed, TrackedDownloadState.Downloading);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Failed);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Warning);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Downloading);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Queued);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Paused);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Delay);
            GivenQueued(GivenEpisode(true, quality), QueueStatus.Unknown);
        }

        // The word in the status column
        private static string Word(Episode episode)
        {
            return episode.DisplayStatus == EpisodeDisplayStatus.EpisodeDownloaded
                ? episode.EpisodeFile.Value.Quality.Quality.Name
                : episode.DisplayStatus.ToString();
        }

        private void ShouldBeGroupedAcrossPages(bool hasFiles, SortDirection direction)
        {
            const int pageSize = 4;

            var total = Get(hasFiles).Count;
            var rows = Enumerable.Range(1, (total / pageSize) + 1).SelectMany(page => Get(hasFiles, direction, page, pageSize)).ToList();

            rows.Select(e => e.Id).Should().OnlyHaveUniqueItems().And.HaveCount(total);

            var words = rows.Select(Word).ToList();
            var groups = words.Where((word, index) => index == 0 || words[index - 1] != word).ToList();

            groups.Should().OnlyHaveUniqueItems();

            if (direction == SortDirection.Descending)
            {
                groups.Should().Equal(Get(hasFiles).Select(Word).Distinct().Reverse());
            }
        }

        [TestCase(SortDirection.Ascending)]
        [TestCase(SortDirection.Descending)]
        public void should_group_missing_by_the_status_shown_across_pages(SortDirection direction)
        {
            GivenEveryMissingStatus();

            Get(false).Select(e => e.DisplayStatus.Value).Distinct().Should()
                .Equal(Enum.GetValues<EpisodeDisplayStatus>().Where(s => s != EpisodeDisplayStatus.EpisodeDownloaded));

            ShouldBeGroupedAcrossPages(false, direction);
        }

        [TestCase(SortDirection.Ascending)]
        [TestCase(SortDirection.Descending)]
        public void should_group_cutoff_unmet_by_the_status_or_quality_shown_across_pages(SortDirection direction)
        {
            // WEBDL and WEBRip share a weight, and each profile has its own order
            Db.Insert(new QualityProfileQualityRank { ProfileId = 1, QualityId = Quality.SDTV.Id, Score = 9 });
            Db.Insert(new QualityProfileQualityRank { ProfileId = 2, QualityId = Quality.SDTV.Id, Score = 1 });

            for (var i = 0; i < 3; i++)
            {
                GivenEpisode(true, Quality.WEBDL1080p);
                GivenEpisode(true, Quality.SDTV);
                GivenEpisode(false, Quality.WEBRip1080p);
                GivenEveryQueueStatus(Quality.HDTV720p);
            }

            ShouldBeGroupedAcrossPages(true, direction);
        }

        [TestCase(SortDirection.Ascending)]
        [TestCase(SortDirection.Descending)]
        public void should_order_by_series_and_episode_within_a_status(SortDirection direction)
        {
            var episodes = Enumerable.Range(0, 6).Select(_ => GivenEpisode()).ToList();
            var expected = episodes.OrderBy(e => e.SeriesId).ThenBy(e => e.EpisodeNumber).Select(e => e.Id);

            Get(false, direction).Select(e => e.Id).Should().Equal(expected);
        }

        [Test]
        public void should_have_problems_first_when_descending()
        {
            var missing = GivenEpisode();
            var notImported = GivenEpisode();
            var queued = GivenEpisode();
            GivenHistory(notImported, EpisodeHistoryEventType.Grabbed);
            GivenQueued(queued, QueueStatus.Queued);

            Get(false, SortDirection.Descending).Select(e => e.Id).Should().Equal(notImported.Id, queued.Id, missing.Id);
        }

        [Test]
        public void should_only_return_the_statuses_filtered_by()
        {
            GivenEveryMissingStatus();

            foreach (var status in Enum.GetValues<EpisodeDisplayStatus>().Where(s => s != EpisodeDisplayStatus.EpisodeDownloaded))
            {
                Get(false, filter: status).Should().NotBeEmpty().And.OnlyContain(e => e.DisplayStatus == status);
            }

            Get(false, filter: [EpisodeDisplayStatus.NotImported, EpisodeDisplayStatus.Missing]).Select(e => e.DisplayStatus).Distinct()
                .Should().Equal(EpisodeDisplayStatus.Missing, EpisodeDisplayStatus.NotImported);
        }

        [Test]
        public void should_filter_cutoff_unmet_by_status()
        {
            GivenEpisode(true, Quality.SDTV);
            var failed = GivenEpisode(true, Quality.SDTV);
            GivenQueued(failed, QueueStatus.Failed);

            Get(true, filter: EpisodeDisplayStatus.DownloadFailed).Select(e => e.Id).Should().Equal(failed.Id);
            Get(true, filter: EpisodeDisplayStatus.Missing).Should().BeEmpty();
        }

        [TestCase(EpisodeHistoryEventType.Grabbed, EpisodeDisplayStatus.NotImported)]
        [TestCase(EpisodeHistoryEventType.DownloadFailed, EpisodeDisplayStatus.DownloadFailed)]
        [TestCase(EpisodeHistoryEventType.DownloadIgnored, EpisodeDisplayStatus.Missing)]
        [TestCase(EpisodeHistoryEventType.EpisodeFileDeleted, EpisodeDisplayStatus.Missing)]
        [TestCase(EpisodeHistoryEventType.DownloadFolderImported, EpisodeDisplayStatus.Missing)]
        [TestCase(EpisodeHistoryEventType.SeriesFolderImported, EpisodeDisplayStatus.Missing)]
        public void should_use_the_last_event_that_says_something_about_the_download(EpisodeHistoryEventType last, EpisodeDisplayStatus expected)
        {
            var episode = GivenEpisode();
            GivenHistory(episode, EpisodeHistoryEventType.DownloadFailed, EpisodeHistoryEventType.Grabbed, last, EpisodeHistoryEventType.EpisodeFileRenamed);

            StatusOf(episode).Should().Be(expected);
            (EpisodeStatusQuery.FromHistory(last) ?? EpisodeDisplayStatus.Missing).Should().Be(expected);
        }

        [Test]
        public void should_show_queue_before_history()
        {
            var episode = GivenEpisode();
            GivenHistory(episode, EpisodeHistoryEventType.DownloadFailed, EpisodeHistoryEventType.Grabbed);
            GivenQueued(episode, QueueStatus.Downloading);

            StatusOf(episode).Should().Be(EpisodeDisplayStatus.Downloading);
        }

        [Test]
        public void should_show_problem_when_queued_more_than_once()
        {
            var episode = GivenEpisode();
            GivenQueued(episode, QueueStatus.Downloading);
            GivenQueued(episode, QueueStatus.Warning);

            StatusOf(episode).Should().Be(EpisodeDisplayStatus.DownloadProblem);
        }

        [Test]
        public void should_ignore_imported_queue_items()
        {
            var episode = GivenEpisode();
            GivenQueued(episode, QueueStatus.Completed, TrackedDownloadState.Imported);

            StatusOf(episode).Should().Be(EpisodeDisplayStatus.Missing);
        }

        [Test]
        public void should_have_a_different_word_for_every_status()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "Localization", "Core", "en.json");
            var strings = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));

            strings.Should().ContainKeys(Enum.GetNames<EpisodeDisplayStatus>());
            Enum.GetNames<EpisodeDisplayStatus>().Select(name => strings[name]).Should().OnlyHaveUniqueItems();
        }
    }
}
