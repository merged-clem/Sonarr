using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.History;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Localization;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.MediaFiles.EpisodeImport.Manual;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.DownloadMatching
{
    public interface IDownloadMatcher
    {
        Dictionary<int, EpisodeDownloadMatch> Match(CleanupScan scan, Action<CleanupProgress> onProgress);
        ManualImportItem GetImportItem(DownloadMatchFile file);
    }

    /// <summary>
    /// Finds the files in the downloads folder that belong to episodes without a file. Read only.
    /// What was grabbed is the strongest link: the download client says which files belong to a torrent, or a folder or
    /// file has the name of the release. A file that is only recognized by its name is never more than likely.
    /// </summary>
    public class DownloadMatcher : IDownloadMatcher
    {
        // Indexers round sizes and count other files, so a complete download can be a little smaller than what they say
        private const double MinimumSizeRatio = 0.9;

        private static readonly Regex SeparatorRegex = new(@"[^\p{L}\p{M}\p{N}]+", RegexOptions.Compiled);
        private static readonly Regex IncompleteFolderRegex = new(@"^[._-]*incomplete([._ -]*downloads?)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly ISeriesService _seriesService;
        private readonly IEpisodeService _episodeService;
        private readonly IHistoryService _historyService;
        private readonly IParsingService _parsingService;
        private readonly IYearSeasonEpisodeMatcher _yearSeasonEpisodeMatcher;
        private readonly ITrackedDownloadService _trackedDownloadService;
        private readonly IManualImportService _manualImportService;
        private readonly ICleanupScanner _cleanupScanner;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        public DownloadMatcher(ISeriesService seriesService,
                               IEpisodeService episodeService,
                               IHistoryService historyService,
                               IParsingService parsingService,
                               IYearSeasonEpisodeMatcher yearSeasonEpisodeMatcher,
                               ITrackedDownloadService trackedDownloadService,
                               IManualImportService manualImportService,
                               ICleanupScanner cleanupScanner,
                               ILocalizationService localizationService,
                               Logger logger)
        {
            _seriesService = seriesService;
            _episodeService = episodeService;
            _historyService = historyService;
            _parsingService = parsingService;
            _yearSeasonEpisodeMatcher = yearSeasonEpisodeMatcher;
            _trackedDownloadService = trackedDownloadService;
            _manualImportService = manualImportService;
            _cleanupScanner = cleanupScanner;
            _localizationService = localizationService;
            _logger = logger;
        }

        public Dictionary<int, EpisodeDownloadMatch> Match(CleanupScan scan, Action<CleanupProgress> onProgress)
        {
            var wanted = new Dictionary<int, Episode>();
            var grabs = new List<Grab>();

            foreach (var series in _seriesService.GetAllSeries())
            {
                var missing = _episodeService.GetEpisodeBySeries(series.Id).Where(e => !e.HasFile).ToList();

                if (missing.Any())
                {
                    missing.ForEach(e => wanted[e.Id] = e);
                    grabs.AddRange(GetGrabs(series, _historyService.GetBySeries(series.Id, null), wanted));
                }
            }

            var releases = new List<Release>();
            var otherVideos = new List<(CleanupDownload Download, CleanupFile File)>();

            FindReleases(scan, grabs, releases, otherVideos);

            var files = releases.SelectMany(r => MatchRelease(r, scan)).ToList();
            var seriesByName = new Dictionary<string, List<Series>>();

            foreach (var group in otherVideos.GroupBy(v => v.Download, v => v.File))
            {
                var videos = GetVideos(group.Key.Files).ToHashSet();
                var unfinishedFolders = group.Key.Files.Where(f => f.Status == CleanupFileStatus.Incomplete).Select(f => Path.GetDirectoryName(f.Path)).ToHashSet();

                files.AddRange(group.Where(videos.Contains).Select(v => MatchByName(group.Key, v, unfinishedFolders, scan, seriesByName)).Where(f => f != null));
            }

            files.RemoveAll(f => !f.EpisodeIds.Any(wanted.ContainsKey));

            for (var i = 0; i < files.Count; i++)
            {
                onProgress(new CleanupProgress { Path = files[i].Path, Checked = i, Total = files.Count });
                Check(files[i], wanted);
            }

            var filesByEpisode = files.SelectMany(f => f.EpisodeIds.Select(e => (EpisodeId: e, File: f))).ToLookup(f => f.EpisodeId, f => f.File);

            foreach (var episodeId in wanted.Keys)
            {
                DoubtSeveral(filesByEpisode[episodeId].Where(f => f.State == DownloadMatchState.Ready).ToList());
            }

            return wanted.Values.ToDictionary(e => e.Id, e => GetEpisodeMatch(e, filesByEpisode[e.Id].ToList(), grabs, releases, scan));
        }

        // Runs the checks of a manual import, with the episodes the file was matched to
        public ManualImportItem GetImportItem(DownloadMatchFile file)
        {
            var trackedDownload = GetTrackedDownload(file.Download.ClientItem?.DownloadId);
            var downloadId = trackedDownload?.ImportItem == null ? null : trackedDownload.DownloadItem.DownloadId;
            var quality = QualityParser.ParseQuality(file.Path);
            var isQualityFromName = quality.Quality != Quality.Unknown && quality.SourceDetectionSource != QualityDetectionSource.Extension;
            var releaseType = file.EpisodeIds.Count > 1 ? ReleaseType.MultiEpisode : ReleaseType.SingleEpisode;

            // A file without a release name of its own gets what is known about the release that was grabbed
            var item = _manualImportService.ReprocessItem(file.Path,
                downloadId,
                file.Series.Id,
                null,
                file.EpisodeIds,
                ReleaseGroupParser.ParseReleaseGroup(file.Path) ?? file.Grab?.Data.GetValueOrDefault(EpisodeHistory.RELEASE_GROUP),
                !isQualityFromName && file.Grab?.Quality != null ? file.Grab.Quality : quality,
                file.Grab?.Languages ?? new List<Language>(),
                0,
                releaseType);

            item.RelativePath = file.RelativePath;
            item.FolderName = file.RelativePath.Contains('/') ? Path.GetFileName(Path.GetDirectoryName(file.Path)) : null;

            return item;
        }

        private static IEnumerable<Grab> GetGrabs(Series series, List<EpisodeHistory> history, Dictionary<int, Episode> wanted)
        {
            return history.Where(h => h.EventType == EpisodeHistoryEventType.Grabbed)
                          .GroupBy(h => (h.DownloadId ?? h.SourceTitle ?? string.Empty).ToUpperInvariant())
                          .Where(g => g.Any(h => wanted.ContainsKey(h.EpisodeId)))
                          .Select(g =>
                          {
                              var last = g.MaxBy(h => h.Date);
                              var later = history.Where(h => last.DownloadId.IsNotNullOrWhiteSpace() &&
                                                             last.DownloadId.Equals(h.DownloadId, StringComparison.OrdinalIgnoreCase) &&
                                                             h.Date >= last.Date)
                                                 .ToList();

                              return new Grab(series,
                                  last,
                                  GetComparableName(StripVideoExtension(last.SourceTitle ?? string.Empty)),
                                  g.Select(h => h.EpisodeId).ToHashSet(),
                                  later.Any(h => h.EventType == EpisodeHistoryEventType.DownloadFailed),
                                  later.Where(h => h.EventType == EpisodeHistoryEventType.DownloadFolderImported).Select(h => h.EpisodeId).ToHashSet());
                          });
        }

        private static void FindReleases(CleanupScan scan, List<Grab> grabs, List<Release> releases, List<(CleanupDownload Download, CleanupFile File)> otherVideos)
        {
            var byDownloadId = grabs.Where(g => g.History.DownloadId.IsNotNullOrWhiteSpace())
                                    .GroupBy(g => g.History.DownloadId, StringComparer.OrdinalIgnoreCase)
                                    .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            // The same release can be grabbed more than once, the last one counts
            var byName = grabs.Where(g => g.Name.Length > 0)
                              .GroupBy(g => g.Name)
                              .ToDictionary(g => g.Key, g => g.MaxBy(x => x.History.Date));

            var byRoot = new Dictionary<(Grab, string), Release>();

            foreach (var download in scan.Downloads)
            {
                var clientGrabs = download.ClientItem == null ? null : byDownloadId.GetValueOrDefault(download.ClientItem.DownloadId);

                foreach (var file in download.Files)
                {
                    var isByClient = clientGrabs != null;
                    var root = download.Path;
                    var fileGrabs = clientGrabs ?? new List<Grab>();

                    if (!isByClient && FindByName(scan.DownloadsFolder, file.Path, byName, out var grab, out var namedPath))
                    {
                        fileGrabs = new List<Grab> { grab };
                        root = namedPath;
                    }

                    foreach (var fileGrab in fileGrabs)
                    {
                        if (!byRoot.TryGetValue((fileGrab, root), out var release))
                        {
                            byRoot[(fileGrab, root)] = release = new Release(fileGrab, root, isByClient, download, new List<CleanupFile>());
                            releases.Add(release);
                        }

                        release.Files.Add(file);
                    }

                    if (fileGrabs.Empty() && CleanupFileTypes.IsVideo(CleanupFileTypes.GetFinishedPath(file.Path)))
                    {
                        otherVideos.Add((download, file));
                    }
                }
            }
        }

        // The file name counts first, then the folders it's in from the inside out. When a folder further out has the same
        // name the whole folder is the release, its other files such as a sample belong to it too.
        private static bool FindByName(string downloadsFolder, string path, Dictionary<string, Grab> byName, out Grab grab, out string root)
        {
            var name = StripVideoExtension(Path.GetFileName(CleanupFileTypes.GetFinishedPath(path)));

            grab = null;
            root = null;

            for (var current = path;
                 current != null && current.Length > downloadsFolder.TrimEnd('/').Length;
                 current = Path.GetDirectoryName(current), name = Path.GetFileName(current))
            {
                if (byName.TryGetValue(GetComparableName(name ?? string.Empty), out var found) && (grab == null || grab == found))
                {
                    grab = found;
                    root = current;
                }
            }

            return grab != null;
        }

        private IEnumerable<DownloadMatchFile> MatchRelease(Release release, CleanupScan scan)
        {
            var grab = release.Grab;
            var clientItem = release.Download.ClientItem;
            var videos = GetVideos(release.Files);
            var isInProgress = IsInProgress(release.Files, clientItem, scan);

            foreach (var video in videos)
            {
                var finishedPath = CleanupFileTypes.GetFinishedPath(video.Path);
                var episodes = FindEpisodes(grab.Series, finishedPath);
                var isOtherEpisode = episodes.Any(e => !grab.EpisodeIds.Contains(e.Id));

                // Without episode numbers of its own the only video of a release for one episode has to be that episode
                var episodeIds = episodes.Empty() && videos.Count == 1 && grab.EpisodeIds.Count == 1
                    ? grab.EpisodeIds.ToList()
                    : episodes.Select(e => e.Id).ToList();

                if (episodeIds.Empty())
                {
                    continue;
                }

                var file = CreateFile(release.Download, video, scan, grab.Series, episodeIds, isInProgress);

                file.Grab = grab.History;
                file.Confidence = DownloadMatchConfidence.Certain;
                file.Evidence = release.IsByClient
                    ? Localize("DownloadMatchEvidenceClient", ("clientName", clientItem.ClientName), ("title", grab.History.SourceTitle))
                    : Localize("DownloadMatchEvidenceRelease", ("title", grab.History.SourceTitle));

                if (isOtherEpisode)
                {
                    file.Doubt(DownloadMatchConfidence.Uncertain, Localize("DownloadMatchCautionOtherEpisode"));
                }

                if (grab.IsFailed)
                {
                    file.Doubt(DownloadMatchConfidence.Uncertain, Localize("DownloadMatchCautionFailed"));
                }

                if (episodeIds.Any(grab.ImportedEpisodeIds.Contains))
                {
                    file.Doubt(DownloadMatchConfidence.Likely, Localize("DownloadMatchCautionImportedBefore"));
                }

                if (clientItem is not { IsFinished: true })
                {
                    DoubtCompleteness(file, release);
                }

                if (!release.IsByClient)
                {
                    DoubtOwner(file);
                }

                yield return file;
            }
        }

        private DownloadMatchFile MatchByName(CleanupDownload download, CleanupFile video, HashSet<string> unfinishedFolders, CleanupScan scan, Dictionary<string, List<Series>> seriesByName)
        {
            var finishedPath = CleanupFileTypes.GetFinishedPath(video.Path);
            var candidates = FindSeries(scan.DownloadsFolder, finishedPath, seriesByName);
            var matches = candidates.Select(s => (Series: s, Episodes: FindEpisodes(s, finishedPath))).Where(m => m.Episodes.Any()).ToList();

            if (matches.Empty())
            {
                return null;
            }

            var match = matches.FirstOrDefault(m => m.Episodes.Any(e => !e.HasFile), matches.First());
            var isInProgress = IsInProgress(new List<CleanupFile> { video }, download.ClientItem, scan);
            var file = CreateFile(download, video, scan, match.Series, match.Episodes.Select(e => e.Id).ToList(), isInProgress);

            file.Confidence = DownloadMatchConfidence.Likely;
            file.Evidence = Localize("DownloadMatchEvidenceName");

            if (candidates.Count > 1)
            {
                file.Doubt(DownloadMatchConfidence.Uncertain, Localize("DownloadMatchCautionSeveralSeries", ("series", candidates.Select(s => s.Title).Join(", "))));
            }

            if (download.ClientItem is not { IsFinished: true } && unfinishedFolders.Contains(Path.GetDirectoryName(video.Path)))
            {
                file.Doubt(DownloadMatchConfidence.Uncertain, Localize("DownloadMatchCautionUnfinishedNearby"));
            }

            DoubtOwner(file);

            return file;
        }

        private static DownloadMatchFile CreateFile(CleanupDownload download, CleanupFile file, CleanupScan scan, Series series, List<int> episodeIds, bool isInProgress)
        {
            return new DownloadMatchFile
            {
                Path = file.Path,
                RelativePath = file.Path.Substring(scan.DownloadsFolder.TrimEnd('/').Length + 1),
                Size = file.Size,
                Identity = file.Identity,
                Series = series,
                EpisodeIds = episodeIds,
                LibraryPath = file.LibraryPath,
                Download = download,
                State = isInProgress ? DownloadMatchState.InProgress : file.LibraryPath != null ? DownloadMatchState.InLibrary : DownloadMatchState.Ready
            };
        }

        // The client knows whether a download is finished. Without it the size is the only thing to go by.
        private void DoubtCompleteness(DownloadMatchFile file, Release release)
        {
            long.TryParse(release.Grab.History.Data.GetValueOrDefault(EpisodeHistory.SIZE), out var grabbedSize);

            if (release.Files.Sum(f => f.Size) < grabbedSize * MinimumSizeRatio)
            {
                file.Doubt(DownloadMatchConfidence.Likely, Localize("DownloadMatchCautionSmaller"));
            }
            else if (grabbedSize <= 0 || release.Download.Reasons.Any(r => r.Reason == CleanupReason.ClientUnavailable))
            {
                file.Doubt(DownloadMatchConfidence.Likely, Localize("DownloadMatchCautionMaybeUnfinished"));
            }
        }

        private void DoubtOwner(DownloadMatchFile file)
        {
            var reasons = file.Download.Reasons;

            if (reasons.Any(r => r.Reason == CleanupReason.OtherCategory))
            {
                file.Doubt(DownloadMatchConfidence.Uncertain,
                    Localize("DownloadMatchCautionOtherCategory", ("clientName", file.Download.ClientItem?.ClientName), ("category", file.Download.ClientItem?.Category)));
            }

            if (reasons.Any(r => r.Reason is CleanupReason.SeveralClientItems or CleanupReason.OwnershipUnclear))
            {
                file.Doubt(DownloadMatchConfidence.Uncertain, Localize("DownloadMatchCautionOwnerUnclear"));
            }
        }

        // The checks that read the file, so only for files that could be imported
        private void Check(DownloadMatchFile file, Dictionary<int, Episode> wanted)
        {
            if (file.State != DownloadMatchState.Ready)
            {
                return;
            }

            var source = file.Download.Files.First(f => f.Path == file.Path);
            var libraryPath = _cleanupScanner.FindCopy(source);

            if (libraryPath != null)
            {
                file.State = DownloadMatchState.InLibrary;
                file.LibraryPath = libraryPath;
                return;
            }

            if (source.Status is CleanupFileStatus.SymbolicLink or CleanupFileStatus.Unreadable)
            {
                file.State = DownloadMatchState.Blocked;
                file.Rejections.Add(Localize(source.Status == CleanupFileStatus.SymbolicLink ? "DownloadMatchSymbolicLink" : "DownloadMatchUnreadable"));
                return;
            }

            if (IsAboutToBeImported(file.Download.ClientItem?.DownloadId))
            {
                file.State = DownloadMatchState.InProgress;
                return;
            }

            if (CleanupFileTypes.IsNamedSample(source.RelativePath))
            {
                file.Doubt(DownloadMatchConfidence.Uncertain, Localize("DownloadMatchCautionSample"));
            }

            if (file.EpisodeIds.Any(e => !wanted.ContainsKey(e)))
            {
                file.Doubt(DownloadMatchConfidence.Uncertain, Localize("DownloadMatchCautionHasFile"));
            }

            try
            {
                file.Rejections.AddRange(GetImportItem(file).Rejections.Select(r => r.Message));
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Unable to check {0}", file.Path);
                file.Rejections.Add(Localize("DownloadMatchUnreadable"));
            }

            if (file.Rejections.Any())
            {
                file.State = DownloadMatchState.Blocked;
            }
        }

        // Hardlinks to the same data are the same file, it doesn't matter which one is imported
        private void DoubtSeveral(List<DownloadMatchFile> files)
        {
            var count = files.Select(f => f.Identity == null ? (0, (ulong)f.Path.GetHashCode()) : (f.Identity.Device, f.Identity.Inode)).Distinct().Count();

            if (count > 1)
            {
                foreach (var file in files)
                {
                    file.Doubt(DownloadMatchConfidence.Uncertain, Localize("DownloadMatchCautionSeveralFiles", ("count", count)));
                }
            }
        }

        private EpisodeDownloadMatch GetEpisodeMatch(Episode episode, List<DownloadMatchFile> files, List<Grab> grabs, List<Release> releases, CleanupScan scan)
        {
            var match = new EpisodeDownloadMatch
            {
                EpisodeId = episode.Id,
                SeriesId = episode.SeriesId,
                State = DownloadMatchState.NotFound
            };

            var importable = files.Where(f => f.State == DownloadMatchState.Ready).ToList();

            if (importable.Any())
            {
                match.State = importable.All(f => f.Confidence == DownloadMatchConfidence.Uncertain) ? DownloadMatchState.Possible : DownloadMatchState.Ready;
                match.Files = importable.OrderBy(f => f.Confidence).ToList();
                return match;
            }

            // What is worth knowing first: something can be done about a blocked file
            foreach (var state in new[] { DownloadMatchState.Blocked, DownloadMatchState.InProgress, DownloadMatchState.InLibrary })
            {
                match.Files = files.Where(f => f.State == state).ToList();

                if (match.Files.Any())
                {
                    match.State = state;
                    return match;
                }
            }

            foreach (var grab in grabs.Where(g => g.EpisodeIds.Contains(episode.Id)).OrderByDescending(g => g.History.Date))
            {
                var release = releases.FirstOrDefault(r => r.Grab == grab);

                if (release != null)
                {
                    var isInProgress = IsInProgress(release.Files, release.Download.ClientItem, scan);

                    match.State = isInProgress ? DownloadMatchState.InProgress : DownloadMatchState.Blocked;
                    match.Message = Localize(GetReleaseMessageKey(release, isInProgress), ("path", release.Root));
                    return match;
                }

                var clientItem = scan.Client.Items.FirstOrDefault(i => i.DownloadId.Equals(grab.History.DownloadId, StringComparison.OrdinalIgnoreCase));

                if (clientItem != null)
                {
                    match.State = clientItem.IsFinished ? DownloadMatchState.NotFound : DownloadMatchState.InProgress;
                    match.Message = Localize(clientItem.IsFinished ? "DownloadMatchClientHasIt" : "DownloadMatchClientNotFinished",
                        ("clientName", clientItem.ClientName),
                        ("path", clientItem.Paths.FirstOrDefault()));
                    return match;
                }
            }

            return match;
        }

        private static string GetReleaseMessageKey(Release release, bool isInProgress)
        {
            if (isInProgress)
            {
                return "DownloadMatchReleaseNotFinished";
            }

            if (release.Files.Any(f => CleanupFileTypes.IsVideo(f.Path)))
            {
                return "DownloadMatchReleaseOtherEpisodes";
            }

            return release.Files.Any(f => f.Status == CleanupFileStatus.Archive) ? "DownloadMatchReleasePacked" : "DownloadMatchReleaseNoVideo";
        }

        private static bool IsInProgress(List<CleanupFile> files, CleanupClientItem clientItem, CleanupScan scan)
        {
            if (clientItem != null)
            {
                return !clientItem.IsFinished;
            }

            return files.Any(f => f.Status == CleanupFileStatus.Incomplete || IsInIncompleteFolder(f.Path, scan));
        }

        private static bool IsInIncompleteFolder(string path, CleanupScan scan)
        {
            return scan.Client.IncompleteFolders.Any(f => path.StartsWith(f.TrimEnd('/') + "/", StringComparison.Ordinal)) ||
                   path.Substring(scan.DownloadsFolder.TrimEnd('/').Length).Split('/').SkipLast(1).Any(p => IncompleteFolderRegex.IsMatch(p));
        }

        private static List<CleanupFile> GetVideos(List<CleanupFile> files)
        {
            var videos = files.Where(f => CleanupFileTypes.IsVideo(CleanupFileTypes.GetFinishedPath(f.Path))).ToList();
            var largest = videos.Select(f => f.Size).DefaultIfEmpty().Max();

            return videos.Where(f => !CleanupFileTypes.IsSample(f.RelativePath, f.Size, largest)).ToList();
        }

        private List<Series> FindSeries(string downloadsFolder, string path, Dictionary<string, List<Series>> seriesByName)
        {
            var name = Path.GetFileName(path);
            var folder = Path.GetDirectoryName(path);

            while (true)
            {
                if (!seriesByName.TryGetValue(name, out var series))
                {
                    var result = _parsingService.GetSeriesMatch(name);

                    seriesByName[name] = series = result?.Series != null
                        ? new List<Series> { result.Series }
                        : result?.AmbiguousSeries?.DistinctBy(s => s.Id).ToList() ?? new List<Series>();
                }

                if (series.Any() || folder == null || folder.Length <= downloadsFolder.TrimEnd('/').Length)
                {
                    return series;
                }

                name = Path.GetFileName(folder);
                folder = Path.GetDirectoryName(folder);
            }
        }

        private List<Episode> FindEpisodes(Series series, string path)
        {
            var info = Parser.Parser.ParsePath(path);

            // A name with only a season doesn't say which episode the file is
            if (info == null || info.FullSeason || info.IsPartialSeason || info.IsSeasonExtra)
            {
                return new List<Episode>();
            }

            var episodes = _parsingService.GetEpisodes(info, series, true) ?? new List<Episode>();

            if (episodes.Empty())
            {
                episodes = _yearSeasonEpisodeMatcher.FindEpisodes(series, path, info) ?? new List<Episode>();
            }

            // A file has to be in one season to be imported
            return episodes.Select(e => e.SeasonNumber).Distinct().Count() == 1 ? episodes : new List<Episode>();
        }

        private bool IsAboutToBeImported(string downloadId)
        {
            return GetTrackedDownload(downloadId) is { Status: TrackedDownloadStatus.Ok, State: TrackedDownloadState.ImportPending or TrackedDownloadState.Importing };
        }

        private TrackedDownload GetTrackedDownload(string downloadId)
        {
            return downloadId.IsNullOrWhiteSpace() ? null : _trackedDownloadService.Find(downloadId);
        }

        private static string GetComparableName(string name)
        {
            return SeparatorRegex.Replace(name.Normalize(), string.Empty).ToLowerInvariant();
        }

        private static string StripVideoExtension(string name)
        {
            return CleanupFileTypes.IsVideo(name) ? Path.GetFileNameWithoutExtension(name) : name;
        }

        private string Localize(string key, params (string Name, object Value)[] tokens)
        {
            return _localizationService.GetLocalizedString(key, tokens.ToDictionary(t => t.Name, t => t.Value ?? string.Empty));
        }

        private record Grab(Series Series, EpisodeHistory History, string Name, HashSet<int> EpisodeIds, bool IsFailed, HashSet<int> ImportedEpisodeIds);

        private record Release(Grab Grab, string Root, bool IsByClient, CleanupDownload Download, List<CleanupFile> Files);
    }
}
