using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.MediaFiles.EpisodeImport
{
    public interface IYearSeasonEpisodeMatcher
    {
        List<Episode> FindEpisodes(Series series, string path, ParsedEpisodeInfo fileEpisodeInfo);
    }

    /// <summary>
    /// Fallback for files on disk numbered S01, S02, ... when the series numbers its seasons by year (2003, 2004, ...).
    /// Season N is only treated as the Nth year when the folder has that year or the file name has the episode title.
    /// When the scene numbering of the series disagrees the folder year is not enough and the title is required.
    /// Callers must only use it after normal matching found nothing, and never for downloads.
    /// </summary>
    public class YearSeasonEpisodeMatcher : IYearSeasonEpisodeMatcher
    {
        private const int MinTitleWords = 2;
        private const int MinTitleLength = 8;

        private static readonly Regex YearRegex = new Regex(@"(?<!\d)(?:19|20)\d{2}(?!\d)", RegexOptions.Compiled);
        private static readonly Regex ApostropheRegex = new Regex(@"['’`]", RegexOptions.Compiled);
        private static readonly Regex WordRegex = new Regex(@"[\p{L}\p{M}\p{N}]+", RegexOptions.Compiled);

        // Followed by one of these a title is most likely a different episode, "Alaska Special" is not "Alaska Special 2"
        private static readonly Regex SequelRegex = new Regex(@"^(?:\d+|[ivx]+|part|pt)$", RegexOptions.Compiled);

        // A title made up of only these words doesn't identify an episode
        private static readonly Regex GenericWordRegex = new Regex(@"^(?:\d+|[ivx]+|the|a|an|and|of|episode|ep|part|pt|chapter|season|series|special|finale|premiere|pilot|show|untitled|tba|tbd)$", RegexOptions.Compiled);

        private readonly IEpisodeService _episodeService;
        private readonly Logger _logger;

        public YearSeasonEpisodeMatcher(IEpisodeService episodeService, Logger logger)
        {
            _episodeService = episodeService;
            _logger = logger;
        }

        public List<Episode> FindEpisodes(Series series, string path, ParsedEpisodeInfo fileEpisodeInfo)
        {
            if (series == null || series.SeriesType != SeriesTypes.Standard || !HasSeasonAndEpisode(fileEpisodeInfo))
            {
                return [];
            }

            var years = GetYearSeasons(series);
            var seasonNumber = fileEpisodeInfo.SeasonNumbers.Single();

            if (seasonNumber < 1 || seasonNumber > years.Count)
            {
                return [];
            }

            var year = years[seasonNumber - 1];
            var folderYears = GetFolderYears(series, path).Intersect(years).ToList();

            if (folderYears.Any(y => y != year))
            {
                _logger.Debug("Season {0} would be {1}, but the folder has a different year, not matching: {2}", seasonNumber, year, path);
                return [];
            }

            var episodes = fileEpisodeInfo.EpisodeNumbers.Select(e => _episodeService.FindEpisode(series.Id, year, e)).ToList();

            if (episodes.Any(e => e == null))
            {
                return [];
            }

            // Scene seasons don't always line up with years, S08E01 can be the 2nd episode of 2010, so the year alone doesn't confirm the episode
            var confirmedByYear = folderYears.Any() && !episodes.Any(e => HasDifferentSceneNumber(series, e, seasonNumber));

            if (!confirmedByYear && !HasEpisodeTitles(series, episodes, fileEpisodeInfo.ReleaseTokens))
            {
                _logger.Debug("Season {0} could be {1}, but the folder year and episode title don't confirm it, not matching: {2}", seasonNumber, year, path);
                return [];
            }

            _logger.Debug("Matched season {0} to {1} using the {2}: {3}", seasonNumber, year, confirmedByYear ? "folder year" : "episode title", path);

            return episodes;
        }

        private static bool HasDifferentSceneNumber(Series series, Episode episode, int seasonNumber)
        {
            return series.UseSceneNumbering &&
                   episode.SceneSeasonNumber.HasValue &&
                   episode.SceneEpisodeNumber.HasValue &&
                   (episode.SceneSeasonNumber != seasonNumber || episode.SceneEpisodeNumber != episode.EpisodeNumber);
        }

        private static bool HasSeasonAndEpisode(ParsedEpisodeInfo info)
        {
            return info != null &&
                   info.SeasonNumbers.Count == 1 &&
                   info.EpisodeNumbers.Any() &&
                   !info.FullSeason &&
                   !info.IsPartialSeason &&
                   !info.IsSeasonExtra &&
                   !info.IsMiniSeries &&
                   !info.IsDaily &&
                   !info.IsAbsoluteNumbering &&
                   !info.Special;
        }

        private static List<int> GetYearSeasons(Series series)
        {
            var seasons = series.Seasons.Select(s => s.SeasonNumber).Where(s => s != 0).Distinct().OrderBy(s => s).ToList();

            return seasons.All(s => s >= 1900 && s <= DateTime.UtcNow.Year + 1) ? seasons : [];
        }

        private static IEnumerable<int> GetFolderYears(Series series, string path)
        {
            var folder = Path.GetDirectoryName(path);
            var folderNames = new List<string>();

            if (series.Path.IsNotNullOrWhiteSpace() && series.Path.IsParentPath(path))
            {
                // Only folders below the series folder, its own year is when the series started
                while (folder.IsNotNullOrWhiteSpace() && !series.Path.PathEquals(folder))
                {
                    folderNames.Add(Path.GetFileName(folder));
                    folder = Path.GetDirectoryName(folder);
                }
            }
            else if (folder.IsNotNullOrWhiteSpace())
            {
                folderNames.Add(Path.GetFileName(folder));
            }

            return folderNames.Where(f => !IsSeriesFolder(series, f))
                              .SelectMany(f => YearRegex.Matches(f))
                              .Select(m => int.Parse(m.Value))
                              .Distinct();
        }

        private static bool IsSeriesFolder(Series series, string folderName)
        {
            var words = GetWords(YearRegex.Replace(folderName, " "));

            return words.Any() && words.SequenceEqual(GetWords(YearRegex.Replace(series.Title ?? string.Empty, " ")));
        }

        private bool HasEpisodeTitles(Series series, List<Episode> episodes, string fileTitle)
        {
            var fileWords = GetWords(fileTitle);
            var titles = episodes.Select(e => GetWords(e.Title)).ToList();

            if (!titles.All(t => IsDistinctive(t) && ContainsTitle(fileWords, t)))
            {
                return false;
            }

            // If the title of another episode fits just as well or better the title doesn't confirm anything
            var shortestTitle = titles.Min(t => t.Count);
            var episodeIds = episodes.Select(e => e.Id).ToHashSet();

            return !_episodeService.GetEpisodeBySeries(series.Id)
                                   .Where(e => !episodeIds.Contains(e.Id))
                                   .Select(e => GetWords(e.Title))
                                   .Any(t => t.Count >= shortestTitle && ContainsTitle(fileWords, t));
        }

        private static bool IsDistinctive(List<string> title)
        {
            return title.Count >= MinTitleWords &&
                   title.Sum(w => w.Length) >= MinTitleLength &&
                   !title.All(w => GenericWordRegex.IsMatch(w));
        }

        private static bool ContainsTitle(List<string> fileWords, List<string> title)
        {
            for (var i = 0; i <= fileWords.Count - title.Count; i++)
            {
                var end = i + title.Count;

                if (fileWords.GetRange(i, title.Count).SequenceEqual(title) &&
                    (end == fileWords.Count || !SequelRegex.IsMatch(fileWords[end])))
                {
                    return true;
                }
            }

            return false;
        }

        private static List<string> GetWords(string text)
        {
            var cleanText = ApostropheRegex.Replace(text ?? string.Empty, string.Empty).RemoveDiacritics().ToLowerInvariant();

            return WordRegex.Matches(cleanText).Select(m => m.Value).ToList();
        }
    }
}
