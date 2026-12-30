using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.Localization;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.MediaFiles.EpisodeImport.Manual;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Tv;
using NzbDrone.Core.Tv.Events;

namespace NzbDrone.Core.DownloadMatching
{
    public interface IDownloadMatchService
    {
        DownloadMatchStatus GetStatus();
        List<EpisodeDownloadMatch> GetBySeries(int seriesId);
        List<EpisodeDownloadMatch> GetByEpisodes(List<int> episodeIds);
        List<int> GetEpisodeIds(List<DownloadMatchState> states);
        List<DownloadMatchImportItem> GetImportItems(List<int> episodeIds);
    }

    // The last result is only kept in memory, a restart needs a new check
    public class DownloadMatchService : IDownloadMatchService,
                                        IExecute<FindDownloadedEpisodesCommand>,
                                        IHandle<EpisodeImportedEvent>,
                                        IHandle<SeriesDeletedEvent>
    {
        private readonly IDownloadsFolderService _downloadsFolderService;
        private readonly ICleanupFolderValidator _folderValidator;
        private readonly ICleanupScanner _scanner;
        private readonly ICleanupClientService _clientService;
        private readonly IDownloadMatcher _matcher;
        private readonly IRootFolderService _rootFolderService;
        private readonly IEpisodeService _episodeService;
        private readonly IFileIdentityProvider _fileIdentityProvider;
        private readonly IDiskProvider _diskProvider;
        private readonly IConfigService _configService;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        private readonly SemaphoreSlim _running = new(1, 1);
        private readonly object _statusLock = new();
        private volatile DownloadMatchStatus _status = new();

        // Imported or deleted while a check was running, its result could still have them
        private HashSet<int> _changedEpisodeIds = new();

        public DownloadMatchService(IDownloadsFolderService downloadsFolderService,
                                    ICleanupFolderValidator folderValidator,
                                    ICleanupScanner scanner,
                                    ICleanupClientService clientService,
                                    IDownloadMatcher matcher,
                                    IRootFolderService rootFolderService,
                                    IEpisodeService episodeService,
                                    IFileIdentityProvider fileIdentityProvider,
                                    IDiskProvider diskProvider,
                                    IConfigService configService,
                                    ILocalizationService localizationService,
                                    Logger logger)
        {
            _downloadsFolderService = downloadsFolderService;
            _folderValidator = folderValidator;
            _scanner = scanner;
            _clientService = clientService;
            _matcher = matcher;
            _rootFolderService = rootFolderService;
            _episodeService = episodeService;
            _fileIdentityProvider = fileIdentityProvider;
            _diskProvider = diskProvider;
            _configService = configService;
            _localizationService = localizationService;
            _logger = logger;
        }

        public DownloadMatchStatus GetStatus()
        {
            return _status;
        }

        public List<EpisodeDownloadMatch> GetBySeries(int seriesId)
        {
            return GetMatches().Values.Where(m => m.SeriesId == seriesId).ToList();
        }

        public List<EpisodeDownloadMatch> GetByEpisodes(List<int> episodeIds)
        {
            var matches = GetMatches();

            return episodeIds.Distinct().Where(matches.ContainsKey).Select(e => matches[e]).ToList();
        }

        public List<int> GetEpisodeIds(List<DownloadMatchState> states)
        {
            return states?.Any() == true
                ? GetMatches().Values.Where(m => states.Contains(m.State)).Select(m => m.EpisodeId).ToList()
                : new List<int>();
        }

        // Without episodes everything that is ready or possible. The files are checked again, they can have changed.
        public List<DownloadMatchImportItem> GetImportItems(List<int> episodeIds)
        {
            var matches = episodeIds?.Any() == true
                ? GetByEpisodes(episodeIds)
                : GetMatches().Values.Where(m => m.State is DownloadMatchState.Ready or DownloadMatchState.Possible).ToList();

            var files = matches.Where(m => m.State is DownloadMatchState.Ready or DownloadMatchState.Possible or DownloadMatchState.Blocked)
                               .SelectMany(m => m.Files)
                               .DistinctBy(f => f.Path)
                               .ToList();

            if (files.Empty())
            {
                return new List<DownloadMatchImportItem>();
            }

            var clientMatcher = new CleanupClientMatcher(_clientService.GetSnapshot(), _fileIdentityProvider, _localizationService);

            return files.Select(f => GetImportItem(f, clientMatcher)).ToList();
        }

        public void Execute(FindDownloadedEpisodesCommand message)
        {
            if (!_running.Wait(0))
            {
                throw new CommandFailedException(_localizationService.GetLocalizedString("DownloadMatchBusy"));
            }

            try
            {
                lock (_statusLock)
                {
                    _changedEpisodeIds = new HashSet<int>();
                }

                Update(new DownloadMatchStatus { IsScanning = true, Scan = _status.Scan });

                var folder = _downloadsFolderService.GetStatus(message.DownloadsFolder);

                if (folder.Problem != null)
                {
                    Fail(folder);
                }

                _logger.ProgressInfo("Looking for missing episodes in {0}", folder.Path);

                try
                {
                    Scan(folder.Path);
                }
                catch (Exception ex) when (ex is DownloadCleanupException or IOException or UnauthorizedAccessException)
                {
                    Fail(new DownloadsFolderStatus { Path = folder.Path, Problem = DownloadsFolderProblem.Other, Message = ex.Message });
                }
            }
            catch (Exception ex) when (ex is not CommandFailedException)
            {
                Update(new DownloadMatchStatus { Failure = new DownloadsFolderStatus { Problem = DownloadsFolderProblem.Other, Message = ex.Message } });
                throw;
            }
            finally
            {
                _running.Release();
            }
        }

        public void Handle(EpisodeImportedEvent message)
        {
            Forget(message.EpisodeInfo.Episodes.Select(e => e.Id));
        }

        public void Handle(SeriesDeletedEvent message)
        {
            var seriesIds = message.Series.Select(s => s.Id).ToHashSet();

            Forget(GetMatches().Values.Where(m => seriesIds.Contains(m.SeriesId)).Select(m => m.EpisodeId).ToList());
        }

        private void Scan(string downloadsFolder)
        {
            var folders = _folderValidator.Resolve(downloadsFolder, _rootFolderService.All().Select(r => r.Path));
            var scan = _scanner.Scan(folders, OnProgress, false);
            var matches = _matcher.Match(scan, OnProgress);

            var unreadable = scan.Downloads.SelectMany(d => d.Files)
                                           .Where(f => f.Status == CleanupFileStatus.Unreadable)
                                           .Select(f => _localizationService.GetLocalizedString("DownloadCleanupLibraryUnreadable", new Dictionary<string, object> { { "path", f.Path } }));

            lock (_statusLock)
            {
                _status = new DownloadMatchStatus
                {
                    Scan = new DownloadMatchScan
                    {
                        ScannedAt = scan.ScannedAt,
                        DownloadsFolder = scan.DownloadsFolder,
                        Problems = scan.Client.Problems.Concat(scan.Problems).Concat(unreadable).Distinct().ToList(),
                        Matches = matches.Where(m => !_changedEpisodeIds.Contains(m.Key)).ToDictionary(m => m.Key, m => m.Value)
                    }
                };
            }

            _logger.ProgressInfo("Found files for {0} missing episodes in the downloads folder", GetEpisodeIds([DownloadMatchState.Ready, DownloadMatchState.Possible]).Count);
        }

        private DownloadMatchImportItem GetImportItem(DownloadMatchFile file, CleanupClientMatcher clientMatcher)
        {
            var source = file.Download.Files.First(f => f.Path == file.Path);

            clientMatcher.Match(file.Download, out var clientItem);

            var result = new DownloadMatchImportItem
            {
                File = file,
                ClientName = clientItem?.ClientName,
                IsSeeding = clientItem?.IsSeeding ?? false,
                CopyMode = GetCopyMode(file)
            };

            string problem = null;

            if (!IsUnchanged(source))
            {
                problem = "DownloadMatchChanged";
            }
            else if (clientItem is { IsFinished: false })
            {
                problem = "DownloadMatchNoLongerFinished";
            }
            else
            {
                try
                {
                    result.Item = _matcher.GetImportItem(file);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Unable to check {0}", file.Path);
                    problem = "DownloadMatchUnreadable";
                }
            }

            result.Item ??= new ManualImportItem
            {
                Path = file.Path,
                RelativePath = file.RelativePath,
                Name = Path.GetFileNameWithoutExtension(file.Path),
                Size = file.Size,
                Series = file.Series,
                Episodes = new List<Episode>(),
                Rejections = new[] { new ImportRejection(ImportRejectionReason.Error, _localizationService.GetLocalizedString(problem)) }
            };

            // An episode can have got a file since, or a file can be for more episodes than the one that was asked for
            result.IsPreselected = problem == null &&
                                   file.State == DownloadMatchState.Ready &&
                                   file.Confidence == DownloadMatchConfidence.Certain &&
                                   result.Item.Rejections.Empty() &&
                                   _episodeService.GetEpisodes(file.EpisodeIds).All(e => !e.HasFile);

            return result;
        }

        private bool IsUnchanged(CleanupFile file)
        {
            try
            {
                return file.Identity != null && file.Identity.HasSameContents(_fileIdentityProvider.GetIdentity(file.Path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Warn(ex, "Unable to read {0}", file.Path);
                return false;
            }
        }

        // Two mounts of the same disk can't be linked between, which is common with Docker
        private DownloadCopyMode GetCopyMode(DownloadMatchFile file)
        {
            if (!_configService.CopyUsingHardlinks)
            {
                return DownloadCopyMode.Copy;
            }

            try
            {
                var rootFolder = _rootFolderService.GetBestRootFolderPath(file.Series.Path);
                var target = _fileIdentityProvider.GetIdentity(_fileIdentityProvider.GetRealPath(rootFolder));
                var sourceMount = _diskProvider.GetMount(file.Path)?.RootDirectory;
                var targetMount = _diskProvider.GetMount(rootFolder)?.RootDirectory;

                return target != null && target.Device == file.Identity?.Device && sourceMount != null && sourceMount == targetMount
                    ? DownloadCopyMode.HardLink
                    : DownloadCopyMode.Copy;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Debug(ex, "Unable to compare the disks of {0} and {1}", file.Path, file.Series.Path);
                return DownloadCopyMode.Copy;
            }
        }

        private IReadOnlyDictionary<int, EpisodeDownloadMatch> GetMatches()
        {
            return _status.Scan?.Matches ?? new Dictionary<int, EpisodeDownloadMatch>();
        }

        // An episode that isn't in the result wasn't checked, so nothing is said about it
        private void Forget(IEnumerable<int> episodeIds)
        {
            lock (_statusLock)
            {
                _changedEpisodeIds.UnionWith(episodeIds);

                var status = _status;

                if (status.Scan == null || !_changedEpisodeIds.Any(status.Scan.Matches.ContainsKey))
                {
                    return;
                }

                _status = new DownloadMatchStatus
                {
                    IsScanning = status.IsScanning,
                    Progress = status.Progress,
                    Failure = status.Failure,
                    Scan = new DownloadMatchScan
                    {
                        ScannedAt = status.Scan.ScannedAt,
                        DownloadsFolder = status.Scan.DownloadsFolder,
                        Problems = status.Scan.Problems,
                        Matches = status.Scan.Matches.Where(m => !_changedEpisodeIds.Contains(m.Key)).ToDictionary(m => m.Key, m => m.Value)
                    }
                };
            }
        }

        private void OnProgress(CleanupProgress progress)
        {
            lock (_statusLock)
            {
                _status = new DownloadMatchStatus { IsScanning = true, Progress = progress, Scan = _status.Scan };
            }
        }

        private void Update(DownloadMatchStatus status)
        {
            lock (_statusLock)
            {
                _status = status;
            }
        }

        // The previous result is dropped too, it's unknown whether it's still true
        private void Fail(DownloadsFolderStatus folder)
        {
            Update(new DownloadMatchStatus { Failure = folder });

            throw new CommandFailedException(folder.Message);
        }
    }
}
