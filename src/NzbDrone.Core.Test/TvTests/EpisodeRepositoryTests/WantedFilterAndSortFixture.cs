using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.DownloadMatching;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Queue;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests.EpisodeRepositoryTests
{
    [TestFixture]
    public class WantedFilterAndSortFixture : DbTest<EpisodeRepository, Episode>
    {
        private static readonly DateTime AirDate = new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private readonly List<QualitiesBelowCutoff> _qualitiesBelowCutoff = [new QualitiesBelowCutoff(1, [Quality.SDTV.Id])];

        private Series _alpha;
        private Series _pokemon;

        [SetUp]
        public void Setup()
        {
            _alpha = GivenSeries("Alpha", "alpha", true);
            _pokemon = GivenSeries("Pokémon", "pokemon", false);
        }

        private Series GivenSeries(string title, string cleanTitle, bool monitored)
        {
            return Db.Insert(Builder<Series>.CreateNew()
                .With(s => s.Id = 0)
                .With(s => s.Title = title)
                .With(s => s.CleanTitle = cleanTitle)
                .With(s => s.SortTitle = cleanTitle)
                .With(s => s.TitleSlug = cleanTitle)
                .With(s => s.TvdbId = RandomNumber)
                .With(s => s.Runtime = 30)
                .With(s => s.QualityProfileId = 1)
                .With(s => s.Monitored = monitored)
                .Build());
        }

        private Episode GivenEpisode(Series series, int season, int number, Action<Episode> configure = null)
        {
            var episode = new Episode
            {
                SeriesId = series.Id,
                SeasonNumber = season,
                EpisodeNumber = number,
                Title = $"Episode {number}",
                AirDateUtc = AirDate,
                Monitored = true
            };

            configure?.Invoke(episode);

            return Db.Insert(episode);
        }

        private Episode GivenEpisodeWithFile(int season, int number, List<Language> languages, MediaInfoModel mediaInfo = null)
        {
            var file = Db.Insert(new EpisodeFile
            {
                SeriesId = _alpha.Id,
                SeasonNumber = season,
                RelativePath = $"{season}x{number}",
                Quality = new QualityModel(Quality.SDTV),
                Languages = languages,
                MediaInfo = mediaInfo
            });

            return GivenEpisode(_alpha, season, number, e => e.EpisodeFileId = file.Id);
        }

        private static PagingSpec<Episode> Spec(string sortKey = "episodes.airDateUtc", SortDirection direction = SortDirection.Ascending, int page = 1, int pageSize = 100)
        {
            return new PagingSpec<Episode> { Page = page, PageSize = pageSize, SortKey = sortKey, SortDirection = direction };
        }

        private static EpisodeStatusQuery InQueue(List<int> episodeIds)
        {
            return new EpisodeStatusQuery((episodeIds ?? []).Select(id => new Queue.Queue { Status = QueueStatus.Queued, Episodes = [new Episode { Id = id }] }));
        }

        private List<int> Missing(WantedEpisodeFilter filter, List<int> queued = null, bool monitored = true)
        {
            var spec = Spec();
            filter.Apply(spec, monitored, queued ?? []);

            var result = Subject.EpisodesWithoutFiles(spec, true, null, InQueue(queued));

            result.TotalRecords.Should().Be(result.Records.Count);

            return result.Records.Select(e => e.Id).ToList();
        }

        private List<int> Sorted(string sortKey, SortDirection direction, List<int> queued = null)
        {
            return Subject.EpisodesWithoutFiles(Spec(sortKey, direction), true, null, InQueue(queued)).Records.Select(e => e.Id).ToList();
        }

        private List<int> SortedCutoff(string sortKey, SortDirection direction, List<int> queued = null)
        {
            return Subject.EpisodesWhereCutoffUnmet(Spec(sortKey, direction), _qualitiesBelowCutoff, false, null, null, InQueue(queued)).Records.Select(e => e.Id).ToList();
        }

        [Test]
        public void should_filter_by_what_was_found_in_the_downloads_folder()
        {
            var found = GivenEpisode(_alpha, 1, 41, _ => { });
            var other = GivenEpisode(_alpha, 1, 42, _ => { });
            var filter = new WantedEpisodeFilter { DownloadMatches = [DownloadMatchState.Ready] };

            List<int> Find(List<int> matched)
            {
                var spec = Spec();
                filter.Apply(spec, true, [], matched);

                return Subject.EpisodesWithoutFiles(spec, true, null, InQueue(null)).Records.Select(e => e.Id).ToList();
            }

            Find([found.Id]).Should().Equal(found.Id).And.NotContain(other.Id);
            Find([]).Should().BeEmpty();
            Find(null).Should().BeEmpty();
        }

        [Test]
        public void should_filter_by_monitored()
        {
            var monitored = GivenEpisode(_alpha, 1, 1);
            var unmonitored = GivenEpisode(_alpha, 1, 2, e => e.Monitored = false);
            var unmonitoredSeries = GivenEpisode(_pokemon, 1, 1);

            Missing(new WantedEpisodeFilter()).Should().Equal(monitored.Id);
            Missing(new WantedEpisodeFilter(), monitored: false).Should().Equal(unmonitored.Id, unmonitoredSeries.Id);
            Missing(new WantedEpisodeFilter { IncludeUnmonitored = true }).Should().Equal(monitored.Id, unmonitored.Id, unmonitoredSeries.Id);
        }

        [Test]
        public void should_filter_by_queue()
        {
            var queued = GivenEpisode(_alpha, 1, 1);
            var notQueued = GivenEpisode(_alpha, 1, 2);

            Missing(new WantedEpisodeFilter { InQueue = true }, [queued.Id]).Should().Equal(queued.Id);
            Missing(new WantedEpisodeFilter { InQueue = false }, [queued.Id]).Should().Equal(notQueued.Id);
        }

        [Test]
        public void should_filter_by_queue_when_queue_is_empty()
        {
            var episode = GivenEpisode(_alpha, 1, 1);

            Missing(new WantedEpisodeFilter { InQueue = true }).Should().BeEmpty();
            Missing(new WantedEpisodeFilter { InQueue = false }).Should().Equal(episode.Id);
        }

        [Test]
        public void should_filter_by_last_search()
        {
            var searched = GivenEpisode(_alpha, 1, 1, e => e.LastSearchTime = AirDate);
            var neverSearched = GivenEpisode(_alpha, 1, 2);

            Missing(new WantedEpisodeFilter { Searched = true }).Should().Equal(searched.Id);
            Missing(new WantedEpisodeFilter { Searched = false }).Should().Equal(neverSearched.Id);
        }

        [Test]
        public void should_filter_by_seasons_including_specials()
        {
            var special = GivenEpisode(_alpha, 0, 1);
            GivenEpisode(_alpha, 1, 1);
            var second = GivenEpisode(_alpha, 2, 1);

            Missing(new WantedEpisodeFilter { SeasonNumbers = [0, 2] }).Should().Equal(special.Id, second.Id);
        }

        [TestCase("alph")]
        [TestCase("ALPHA")]
        public void should_filter_by_part_of_series_title(string title)
        {
            var alpha = GivenEpisode(_alpha, 1, 1);
            GivenEpisode(_pokemon, 1, 1);

            Missing(new WantedEpisodeFilter { SeriesTitle = title, IncludeUnmonitored = true }).Should().Equal(alpha.Id);
        }

        [TestCase("pokemon")]
        [TestCase("Pokémon")]
        public void should_filter_by_series_title_without_accents(string title)
        {
            GivenEpisode(_alpha, 1, 1);
            var pokemon = GivenEpisode(_pokemon, 1, 1);

            Missing(new WantedEpisodeFilter { SeriesTitle = title, IncludeUnmonitored = true }).Should().Equal(pokemon.Id);
        }

        [Test]
        public void should_filter_by_air_date_including_start_and_excluding_end()
        {
            GivenEpisode(_alpha, 1, 1, e => e.AirDateUtc = AirDate.AddDays(-1));
            var start = GivenEpisode(_alpha, 1, 2);
            GivenEpisode(_alpha, 1, 3, e => e.AirDateUtc = AirDate.AddDays(1));

            Missing(new WantedEpisodeFilter { AiredAfter = AirDate, AiredBefore = AirDate.AddDays(1) }).Should().Equal(start.Id);
        }

        [Test]
        public void should_sort_by_season_and_episode_number_as_numbers()
        {
            var tenth = GivenEpisode(_alpha, 10, 2);
            var second = GivenEpisode(_alpha, 2, 10);

            Sorted("episodes.seasonNumber", SortDirection.Ascending).Should().Equal(second.Id, tenth.Id);
            Sorted("episodes.seasonNumber", SortDirection.Descending).Should().Equal(tenth.Id, second.Id);
            Sorted("episodes.episodeNumber", SortDirection.Ascending).Should().Equal(tenth.Id, second.Id);
            Sorted("episodes.episodeNumber", SortDirection.Descending).Should().Equal(second.Id, tenth.Id);
        }

        [Test]
        public void should_sort_by_episode_title_ignoring_case()
        {
            var b = GivenEpisode(_alpha, 1, 1, e => e.Title = "Banana");
            var a = GivenEpisode(_alpha, 1, 2, e => e.Title = "apple");

            Sorted("episodes.title", SortDirection.Ascending).Should().Equal(a.Id, b.Id);
            Sorted("episodes.title", SortDirection.Descending).Should().Equal(b.Id, a.Id);
        }

        [Test]
        public void should_sort_missing_by_status()
        {
            var unmonitored = GivenEpisode(_alpha, 1, 1, e => e.Monitored = false);
            var missing = GivenEpisode(_alpha, 1, 2);
            var queued = GivenEpisode(_alpha, 1, 3);

            Sorted("status", SortDirection.Ascending, [queued.Id]).Should().Equal(unmonitored.Id, missing.Id, queued.Id);
            Sorted("status", SortDirection.Descending, [queued.Id]).Should().Equal(queued.Id, missing.Id, unmonitored.Id);
        }

        [Test]
        public void should_return_every_episode_once_across_pages_when_sort_values_are_equal()
        {
            var ids = Enumerable.Range(1, 25).Select(n => GivenEpisode(_alpha, 1, 26 - n).Id).ToList();

            var pages = Enumerable.Range(1, 3)
                .Select(page => Subject.EpisodesWithoutFiles(Spec("episodes.seasonNumber", SortDirection.Descending, page, 10), true))
                .ToList();

            pages.Should().OnlyContain(p => p.TotalRecords == 25);
            pages.SelectMany(p => p.Records).Select(e => e.Id).Should().Equal(ids.AsEnumerable().Reverse());
        }

        [Test]
        public void should_sort_cutoff_unmet_by_status()
        {
            var first = GivenEpisodeWithFile(1, 1, [Language.English]);
            var queued = GivenEpisodeWithFile(1, 2, [Language.English]);

            SortedCutoff("status", SortDirection.Ascending, [queued.Id]).Should().Equal(first.Id, queued.Id);
            SortedCutoff("status", SortDirection.Descending, [queued.Id]).Should().Equal(queued.Id, first.Id);
        }

        [Test]
        public void should_sort_cutoff_unmet_by_language_name()
        {
            var multiple = GivenEpisodeWithFile(1, 1, [Language.English, Language.French]);
            var spanish = GivenEpisodeWithFile(1, 2, [Language.Spanish]);
            var english = GivenEpisodeWithFile(1, 3, [Language.English]);

            SortedCutoff("languages", SortDirection.Ascending).Should().Equal(english.Id, multiple.Id, spanish.Id);
            SortedCutoff("languages", SortDirection.Descending).Should().Equal(spanish.Id, multiple.Id, english.Id);
        }

        [TestCase("audioInfo")]
        [TestCase("audioLanguages")]
        [TestCase("subtitleLanguages")]
        [TestCase("videoCodec")]
        [TestCase("videoDynamicRangeType")]
        public void should_sort_cutoff_unmet_by_media_info(string sortKey)
        {
            var last = GivenEpisodeWithFile(1, 1, [Language.English], GivenMediaInfo("hevc", HdrFormat.Hdr10, "eac3", "spa"));
            var first = GivenEpisodeWithFile(1, 2, [Language.English], GivenMediaInfo("av1", HdrFormat.DolbyVision, "aac", "eng"));
            var none = GivenEpisodeWithFile(1, 3, [Language.English]);

            SortedCutoff(sortKey, SortDirection.Ascending).Should().Equal(none.Id, first.Id, last.Id);
            SortedCutoff(sortKey, SortDirection.Descending).Should().Equal(last.Id, first.Id, none.Id);
        }

        [Test]
        public void should_page_and_count_when_sorting_cutoff_unmet_by_file_column()
        {
            var ids = Enumerable.Range(1, 5).Select(n => GivenEpisodeWithFile(1, n, [Language.English]).Id).ToList();
            var spec = Subject.EpisodesWhereCutoffUnmet(Spec("languages", SortDirection.Ascending, 2, 2), _qualitiesBelowCutoff, false);

            spec.TotalRecords.Should().Be(5);
            spec.Records.Select(e => e.Id).Should().Equal(ids.Skip(2).Take(2));
            spec.Records.Should().OnlyContain(e => e.Series.Id == _alpha.Id);
        }

        private static MediaInfoModel GivenMediaInfo(string videoFormat, HdrFormat hdrFormat, string audioFormat, string language)
        {
            return new MediaInfoModel
            {
                VideoFormat = videoFormat,
                VideoHdrFormat = hdrFormat,
                AudioStreams = [new MediaInfoAudioStreamModel { Format = audioFormat, Language = language, Channels = 2 }],
                SubtitleStreams = [new MediaInfoSubtitleStreamModel { Language = language }]
            };
        }
    }
}
