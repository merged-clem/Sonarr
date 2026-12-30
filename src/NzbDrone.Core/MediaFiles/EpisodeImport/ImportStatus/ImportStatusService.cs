using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.History;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.MediaFiles.EpisodeImport.ImportStatus
{
    public interface IImportStatusService
    {
        List<EpisodeHistory> GetLastHistoryBySeries(int seriesId);
        List<EpisodeHistory> GetLastHistoryByEpisodes(List<int> episodeIds);
        SeriesFilesStatus GetFilesStatus(int seriesId);
    }

    /// <summary>
    /// Collects what is known about why episodes don't have a file.
    /// Import rejections aren't persisted, so the results of the last disk scan are remembered. Files that weren't
    /// scanned since startup are checked when asked for, limited because that can require reading the media info.
    /// </summary>
    public class ImportStatusService : IImportStatusService, IHandle<SeriesScanImportedEvent>
    {
        private const int MaxFilesToCheck = 25;

        private static readonly TimeSpan CacheLifetime = TimeSpan.FromDays(7);

        private static readonly HashSet<EpisodeHistoryEventType> RelevantEventTypes = new()
        {
            EpisodeHistoryEventType.Grabbed,
            EpisodeHistoryEventType.SeriesFolderImported,
            EpisodeHistoryEventType.DownloadFolderImported,
            EpisodeHistoryEventType.DownloadFailed,
            EpisodeHistoryEventType.DownloadIgnored,
            EpisodeHistoryEventType.EpisodeFileDeleted
        };

        private readonly IHistoryService _historyService;
        private readonly IEpisodeService _episodeService;
        private readonly ISeriesService _seriesService;
        private readonly IMediaFileService _mediaFileService;
        private readonly IDiskScanService _diskScanService;
        private readonly IMakeImportDecision _importDecisionMaker;
        private readonly IRootFolderService _rootFolderService;
        private readonly IDiskProvider _diskProvider;
        private readonly ICached<UnimportedFile> _checkedFiles;
        private readonly Logger _logger;

        public ImportStatusService(IHistoryService historyService,
                                   IEpisodeService episodeService,
                                   ISeriesService seriesService,
                                   IMediaFileService mediaFileService,
                                   IDiskScanService diskScanService,
                                   IMakeImportDecision importDecisionMaker,
                                   IRootFolderService rootFolderService,
                                   IDiskProvider diskProvider,
                                   ICacheManager cacheManager,
                                   Logger logger)
        {
            _historyService = historyService;
            _episodeService = episodeService;
            _seriesService = seriesService;
            _mediaFileService = mediaFileService;
            _diskScanService = diskScanService;
            _importDecisionMaker = importDecisionMaker;
            _rootFolderService = rootFolderService;
            _diskProvider = diskProvider;
            _checkedFiles = cacheManager.GetCache<UnimportedFile>(GetType());
            _logger = logger;
        }

        public List<EpisodeHistory> GetLastHistoryBySeries(int seriesId)
        {
            var episodeIds = _episodeService.GetEpisodeBySeries(seriesId).Where(e => !e.HasFile).Select(e => e.Id).ToHashSet();

            if (episodeIds.Empty())
            {
                return new List<EpisodeHistory>();
            }

            return GetLastHistory(_historyService.GetBySeries(seriesId, null).Where(h => episodeIds.Contains(h.EpisodeId)));
        }

        public List<EpisodeHistory> GetLastHistoryByEpisodes(List<int> episodeIds)
        {
            return GetLastHistory(episodeIds.Distinct().SelectMany(e => _historyService.FindByEpisodeId(e)));
        }

        public SeriesFilesStatus GetFilesStatus(int seriesId)
        {
            var series = _seriesService.GetSeries(seriesId);
            var seriesFiles = _mediaFileService.GetFilesBySeries(seriesId);

            if (!_diskProvider.FolderExists(series.Path))
            {
                return GetMissingFolderStatus(series, seriesFiles);
            }

            var videoFiles = _diskScanService.FilterPaths(series.Path, _diskScanService.GetVideoFiles(series.Path));
            var unmappedFiles = MediaFileService.FilterExistingFiles(videoFiles, seriesFiles, series);

            var result = new List<UnimportedFile>();
            var filesToCheck = new List<string>();

            foreach (var path in unmappedFiles)
            {
                var checkedFile = FindCheckedFile(series, path);

                if (checkedFile != null)
                {
                    result.Add(checkedFile);
                }
                else if (filesToCheck.Count < MaxFilesToCheck)
                {
                    filesToCheck.Add(path);
                }
                else
                {
                    result.Add(new UnimportedFile
                    {
                        SeriesId = series.Id,
                        Path = path,
                        RelativePath = series.Path.GetRelativePath(path)
                    });
                }
            }

            if (filesToCheck.Any())
            {
                _logger.Debug("Checking {0} files of {1} that weren't scanned since startup", filesToCheck.Count, series);

                result.AddRange(_importDecisionMaker.GetImportDecisions(filesToCheck, series, false)
                                                    .Select(d => Remember(series, d, d.Rejections.Select(r => r.Message))));
            }

            return new SeriesFilesStatus
            {
                UnimportedFiles = result.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList()
            };
        }

        public void Handle(SeriesScanImportedEvent message)
        {
            foreach (var importResult in message.ImportResults)
            {
                if (importResult.Result == ImportResultType.Imported)
                {
                    _checkedFiles.Remove(importResult.ImportDecision.LocalEpisode.Path);
                }
                else
                {
                    Remember(message.Series, importResult.ImportDecision, importResult.Errors);
                }
            }
        }

        private static List<EpisodeHistory> GetLastHistory(IEnumerable<EpisodeHistory> history)
        {
            return history.Where(h => RelevantEventTypes.Contains(h.EventType))
                          .GroupBy(h => h.EpisodeId)
                          .Select(g => g.OrderByDescending(h => h.Date).ThenByDescending(h => h.Id).First())
                          .ToList();
        }

        // Same conditions a disk scan is skipped for
        private SeriesFilesStatus GetMissingFolderStatus(Series series, List<EpisodeFile> seriesFiles)
        {
            var rootFolder = _rootFolderService.GetBestRootFolderPath(series.Path);
            var status = new SeriesFilesStatus { RootFolderPath = rootFolder };

            if (!_diskProvider.FolderExists(rootFolder))
            {
                status.ScanSkippedReason = SeriesScanSkippedReason.RootFolderDoesNotExist;
            }
            else if (seriesFiles.Any() && _diskProvider.FolderEmpty(rootFolder))
            {
                // Without any files an empty root folder is expected, nothing was imported yet
                status.ScanSkippedReason = SeriesScanSkippedReason.RootFolderIsEmpty;
            }

            return status;
        }

        private UnimportedFile FindCheckedFile(Series series, string path)
        {
            var checkedFile = _checkedFiles.Find(path);

            if (checkedFile == null || checkedFile.SeriesId != series.Id)
            {
                return null;
            }

            try
            {
                return _diskProvider.GetFileSize(path) == checkedFile.Size ? checkedFile : null;
            }
            catch (IOException ex)
            {
                _logger.Debug(ex, "Unable to get the size of {0}", path);
                return null;
            }
        }

        private UnimportedFile Remember(Series series, ImportDecision decision, IEnumerable<string> reasons)
        {
            var localEpisode = decision.LocalEpisode;

            var file = new UnimportedFile
            {
                SeriesId = series.Id,
                Path = localEpisode.Path,
                RelativePath = series.Path.GetRelativePath(localEpisode.Path),
                Size = localEpisode.Size,
                EpisodeIds = localEpisode.Episodes?.Select(e => e.Id).ToList() ?? new List<int>(),
                Checked = DateTime.UtcNow,
                Reasons = reasons.ToList()
            };

            _checkedFiles.Set(file.Path, file, CacheLifetime);

            return file;
        }
    }
}
