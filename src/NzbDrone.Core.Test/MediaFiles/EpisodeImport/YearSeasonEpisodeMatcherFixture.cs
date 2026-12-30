using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Serializer;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.MediaFiles.EpisodeImport
{
    [TestFixture]
    public class YearSeasonEpisodeMatcherFixture : CoreTest<YearSeasonEpisodeMatcher>
    {
        private Series _series;
        private List<Episode> _episodes;

        [SetUp]
        public void Setup()
        {
            // Real episode list (TVDB aired order), seasons 0 and 2003-2018
            GivenEpisodes(Json.Deserialize<List<Episode>>(ReadAllText("Files/year_season_episodes.json")));

            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.FindEpisode(1, It.IsAny<int>(), It.IsAny<int>()))
                  .Returns<int, int, int>((_, s, e) => _episodes.SingleOrDefault(x => x.SeasonNumber == s && x.EpisodeNumber == e));

            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.GetEpisodeBySeries(1))
                  .Returns(() => _episodes);
        }

        private void GivenEpisodes(List<Episode> episodes)
        {
            _episodes = episodes;

            for (var i = 0; i < _episodes.Count; i++)
            {
                _episodes[i].Id = i + 1;
                _episodes[i].SeriesId = 1;
            }

            _series = new Series
            {
                Id = 1,
                Title = "MythBusters",
                Path = @"C:\TV\MythBusters (2003)".AsOsAgnostic(),
                SeriesType = SeriesTypes.Standard,
                Year = 2003,
                Seasons = _episodes.Select(e => e.SeasonNumber).Distinct().Select(s => new Season { SeasonNumber = s }).ToList()
            };
        }

        private void GivenSeasons(params int[] seasons)
        {
            GivenEpisodes(seasons.SelectMany(s => Enumerable.Range(1, 20).Select(e => new Episode { SeasonNumber = s, EpisodeNumber = e, Title = $"Myth {s} {e}" })).ToList());
        }

        private string Match(string relativePath)
        {
            return MatchPath(@"C:\TV\MythBusters (2003)\".AsOsAgnostic() + relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
        }

        private string MatchPath(string path)
        {
            var episodes = Subject.FindEpisodes(_series, path, Parser.Parser.ParsePath(path));

            return episodes.Any() ? string.Join(",", episodes.Select(e => $"{e.SeasonNumber}x{e.EpisodeNumber}")) : null;
        }

        [TestCase("Season 06 - 2008/Mythbusters S06E08 Shark Week Special 2.mkv", 8)]
        [TestCase("Season 06 - 2008/Mythbusters S06E09 Exploding Steak - Angry Fuel Efficiency.mkv", 9)]
        [TestCase("Season 06 - 2008/Mythbusters S06E10 NASA Moon Landing.mkv", 10)]
        [TestCase("Season 06 - 2008/Mythbusters S06E11 Viral Hour.mkv", 11)]
        [TestCase("Season 06 - 2008/Mythbusters S06E12 Phone Book Fiction - Blackpowder Shark.mkv", 12)]
        [TestCase("Season 06 - 2008/Mythbusters S06E13 Water Stun Gun - Fiery Fables.mkv", 13)]
        [TestCase("Season 06 - 2008/Mythbusters S06E14 Blind Driving - Golf Galore.mkv", 14)]
        [TestCase("Season 06 - 2008/Mythbusters S06E15 Ninjas Special 2.mkv", 15)]
        [TestCase("Season 06 - 2008/Mythbusters S06E16 - Beer Goggles - Stone Cold Sober - Hwacha.mkv", 16)]
        [TestCase("Season 06 - 2008/Mythbusters S06E17 Motocycle Flip - Prison Break.mkv", 17)]
        [TestCase("Season 06 - 2008/Mythbusters S06E18 What Is Bulletproof 2 - Coffin Punch.mkv", 18)]
        [TestCase("Season 06 - 2008/Mythbusters S06E19 Idioms Special - End With a Bang.mkv", 19)]
        [TestCase("Season 06 - 2008/Mythbusters S06E20 Viewer Special Threequel.mkv", 20)]
        public void should_match_2008_files(string path, int episode)
        {
            Match(path).Should().Be($"2008x{episode}");
        }

        [TestCase("Season 07 - 2009/MythBusters S07E01 Demolition Derby Special.avi", 1)]
        [TestCase("Season 07 - 2009/MythBusters S07E02 Alaska Special 2.avi", 2)]
        [TestCase("Season 07 - 2009/MythBusters S07E03 Banana Slip - Double Dip.avi", 3)]
        [TestCase("Season 07 - 2009/MythBusters S07E04 YouTube Special.avi", 4)]
        [TestCase("Season 07 - 2009/MythBusters S07E05 Swimming in Syrup - Splitting a Bullet.avi", 5)]
        [TestCase("Season 07 - 2009/MythBusters S07E06 Exploding Bumper - Galloping Hungarian Archers.avi", 6)]
        [TestCase("Season 07 - 2009/MythBusters S07E07 Seesaw Saga.avi", 7)]
        [TestCase("Season 07 - 2009/MythBusters S07E08 Thermite Vs Ice - Car Stereo SKS Rifle - Hunting Pistol Thumb Severed.avi", 8)]
        public void should_match_2009_files(string path, int episode)
        {
            Match(path).Should().Be($"2009x{episode}");
        }

        [TestCase("Season 06/Mythbusters S06E10 NASA Moon Landing.mkv", "2008x10")]
        [TestCase("Season 06/Mythbusters S06E19 Idioms Special - End With a Bang.mkv", "2008x19")]
        [TestCase("Season 06/Mythbusters.S06E11.Viral.Hour.720p.HDTV.x264-GRP.mkv", "2008x11")]
        [TestCase("Season 06/Mythbusters S06E07 Alaska Special.mkv", "2008x7")]
        [TestCase("Season 07/MythBusters S07E02 Alaska Special 2.avi", "2009x2")]
        [TestCase("Season 07/MythBusters S07E03 Banana Slip - Double Dip.avi", "2009x3")]
        [TestCase("Season 07/MythBusters S07E08 Thermite Vs Ice - Car Stereo SKS Rifle.avi", "2009x8")]
        [TestCase("MythBusters S07E07 Seesaw Saga.avi", "2009x7")]
        public void should_match_by_episode_title_without_folder_year(string path, string expected)
        {
            Match(path).Should().Be(expected);
        }

        [TestCase("Season 06/Mythbusters S06E12 Phone Book Fiction - Blackpowder Shark.mkv", TestName = "typo")]
        [TestCase("Season 06/Mythbusters S06E17 Motocycle Flip - Prison Break.mkv", TestName = "another typo")]
        [TestCase("Season 06/Mythbusters S06E08 Shark Week Special 2.mkv", TestName = "different title")]
        [TestCase("Season 06/Mythbusters S06E15 Ninjas 2.mkv", TestName = "title too short")]
        [TestCase("Season 06/Mythbusters S06E20.mkv", TestName = "no title")]
        [TestCase("Season 06/Mythbusters S06E07 Alaska Special 2.mkv", TestName = "title of the sequel")]
        [TestCase("Season 06/Mythbusters S06E11 Viral Hour 2.mkv", TestName = "title of an unknown sequel")]
        [TestCase("Season 06/Mythbusters S06E11 NASA Moon Landing.mkv", TestName = "title of another episode")]
        [TestCase("Season 06/Mythbusters S06E11 Viral Hour - NASA Moon Landing.mkv", TestName = "titles of two episodes")]
        [TestCase("Season 06/Mythbusters S06E11 Viral Hours.mkv", TestName = "title inside a longer word")]
        public void should_not_match_without_folder_year_when_title_does_not_confirm(string path)
        {
            Match(path).Should().BeNull();
        }

        [TestCase("Episode 5")]
        [TestCase("Part 5")]
        [TestCase("Season Finale")]
        [TestCase("Pilot")]
        [TestCase("TBA")]
        [TestCase("")]
        [TestCase(null)]
        public void should_not_match_by_generic_title(string title)
        {
            _episodes.Single(e => e.SeasonNumber == 2008 && e.EpisodeNumber == 5).Title = title;

            Match($"Season 06/Mythbusters S06E05 {title}.mkv").Should().BeNull();
        }

        [Test]
        public void should_not_match_by_title_shared_with_another_episode()
        {
            _episodes.Single(e => e.SeasonNumber == 2010 && e.EpisodeNumber == 1).Title = "Viral Hour";

            Match("Season 06/Mythbusters S06E11 Viral Hour.mkv").Should().BeNull();
        }

        [Test]
        public void should_not_use_year_of_series_folder()
        {
            Match("Mythbusters S01E05.mkv").Should().BeNull();
            Match("Season 01/Mythbusters S01E05.mkv").Should().BeNull();
            Match("MythBusters (2003)/Mythbusters S01E05.mkv").Should().BeNull();
            MatchPath(@"C:\Files\MythBusters (2003)\Mythbusters S01E05.mkv".AsOsAgnostic()).Should().BeNull();
            MatchPath(@"C:\Files\2003\Unsorted\Mythbusters S01E05.mkv".AsOsAgnostic()).Should().BeNull();

            Match("Season 01 - 2003/Mythbusters S01E05.mkv").Should().Be("2003x5");
        }

        [Test]
        public void should_use_year_of_season_folder_outside_series_folder()
        {
            MatchPath(@"C:\Files\Season 06 - 2008\Mythbusters S06E12.mkv".AsOsAgnostic()).Should().Be("2008x12");
        }

        [TestCase("Season 06 - 2009/Mythbusters S06E10 NASA Moon Landing.mkv")]
        [TestCase("Season 06 - 2008-2009/Mythbusters S06E10 NASA Moon Landing.mkv")]
        [TestCase("2003-2018 Complete/Season 06 - 2008/Mythbusters S06E10.mkv")]
        [TestCase("Season 06 - 12008/Mythbusters S06E10.mkv")]
        public void should_not_match_when_folder_year_is_different_or_ambiguous(string path)
        {
            Match(path).Should().BeNull();
        }

        [TestCase("Season 06 - 2008/Mythbusters S06E21 Something New.mkv")]
        [TestCase("Season 06 - 2008/Mythbusters S06E20-E21.mkv")]
        [TestCase("Season 17 - 2019/Mythbusters S17E01.mkv")]
        [TestCase("Season 2008/Mythbusters S2008E21.mkv")]
        public void should_not_match_when_episode_or_season_is_missing(string path)
        {
            Match(path).Should().BeNull();
        }

        [Test]
        public void should_require_title_when_scene_numbering_disagrees_with_year()
        {
            // As mapped on TheXEM: 2010x01 is S07E24 and 2010x02 is S08E01, while all of 2008 is S06
            _series.UseSceneNumbering = true;

            foreach (var episode in _episodes.Where(e => e.SeasonNumber == 2010))
            {
                episode.SceneSeasonNumber = episode.EpisodeNumber == 1 ? 7 : 8;
                episode.SceneEpisodeNumber = episode.EpisodeNumber == 1 ? 24 : episode.EpisodeNumber - 1;
            }

            foreach (var episode in _episodes.Where(e => e.SeasonNumber == 2008))
            {
                episode.SceneSeasonNumber = 6;
                episode.SceneEpisodeNumber = episode.EpisodeNumber;
            }

            var first = _episodes.Single(e => e.SeasonNumber == 2010 && e.EpisodeNumber == 1).Title;
            var second = _episodes.Single(e => e.SeasonNumber == 2010 && e.EpisodeNumber == 2).Title;

            Match("Season 08 - 2010/Mythbusters S08E01.mkv").Should().BeNull();
            Match($"Season 08 - 2010/Mythbusters S08E01 {second}.mkv").Should().BeNull();
            Match($"Season 08 - 2010/Mythbusters S08E01 {first}.mkv").Should().Be("2010x1");
            Match("Season 06 - 2008/Mythbusters S06E12.mkv").Should().Be("2008x12");
        }

        [Test]
        public void should_match_all_episodes_of_multi_episode_file()
        {
            Match("Season 06 - 2008/Mythbusters S06E10E11.mkv").Should().Be("2008x10,2008x11");
            Match("Season 06/Mythbusters S06E10-E11 NASA Moon Landing - Viral Hour.mkv").Should().Be("2008x10,2008x11");
        }

        [Test]
        public void should_require_every_title_of_multi_episode_file()
        {
            Match("Season 06/Mythbusters S06E10-E11 NASA Moon Landing.mkv").Should().BeNull();
        }

        [TestCase("Specials/Mythbusters S00E05 Something.mkv")]
        [TestCase("Season 06 - 2008/Mythbusters S00E05 Something.mkv")]
        [TestCase("Season 06 - 2008/Mythbusters S06E00 Something.mkv")]
        [TestCase("Season 06 - 2008/Mythbusters S06.mkv")]
        [TestCase("Season 06 - 2008/Mythbusters 2008.10.08.mkv")]
        [TestCase("Season 06 - 2008/Mythbusters E05.mkv")]
        [TestCase("Season 06 - 2008/[Group] Mythbusters - 105 [720p].mkv")]
        [TestCase("Season 06 - 2008/random.mkv")]
        public void should_not_match_files_without_standard_season_and_episode(string path)
        {
            Match(path).Should().BeNull();
        }

        [TestCase(SeriesTypes.Daily)]
        [TestCase(SeriesTypes.Anime)]
        public void should_only_match_standard_series(SeriesTypes seriesType)
        {
            _series.SeriesType = seriesType;

            Match("Season 06 - 2008/Mythbusters S06E10 NASA Moon Landing.mkv").Should().BeNull();
        }

        [Test]
        public void should_not_match_when_seasons_are_not_all_years()
        {
            GivenSeasons(0, 1, 2, 3, 4, 5);
            Match("Season 06 - 2008/Mythbusters S06E10.mkv").Should().BeNull();
            Match("Season 05 - 2008/Mythbusters S05E30.mkv").Should().BeNull();

            GivenSeasons(0, 1, 2003, 2004, 2005);
            Match("Season 02 - 2003/Mythbusters S02E10.mkv").Should().BeNull();

            GivenSeasons(0);
            Match("Season 01 - 2003/Mythbusters S01E10.mkv").Should().BeNull();
        }

        [Test]
        public void should_count_seasons_instead_of_years()
        {
            GivenSeasons(0, 2003, 2005, 2008);

            Match("Season 03 - 2008/Mythbusters S03E10.mkv").Should().Be("2008x10");
            Match("Season 03 - 2005/Mythbusters S03E10.mkv").Should().BeNull();
        }
    }
}
