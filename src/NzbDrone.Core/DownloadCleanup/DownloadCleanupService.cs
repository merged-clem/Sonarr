using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.RootFolders;

namespace NzbDrone.Core.DownloadCleanup
{
    public interface IDownloadCleanupService
    {
        CleanupState GetState();
        CleanupDefaults GetDefaults();
        CleanupPreview GetPreview(string scanId, List<string> downloadIds);
    }

    // The last scan is only kept in memory, a restart needs a new one
    public class DownloadCleanupService : IDownloadCleanupService, IExecute<ScanDownloadsCommand>, IExecute<RemoveDownloadsCommand>
    {
        private readonly ICleanupFolderValidator _folderValidator;
        private readonly ICleanupScanner _scanner;
        private readonly ICleanupRemover _remover;
        private readonly ICleanupClientService _clientService;
        private readonly IRootFolderService _rootFolderService;
        private readonly IFileIdentityProvider _fileIdentityProvider;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        private readonly SemaphoreSlim _running = new(1, 1);
        private volatile CleanupState _state = new();

        public DownloadCleanupService(ICleanupFolderValidator folderValidator,
                                      ICleanupScanner scanner,
                                      ICleanupRemover remover,
                                      ICleanupClientService clientService,
                                      IRootFolderService rootFolderService,
                                      IFileIdentityProvider fileIdentityProvider,
                                      ILocalizationService localizationService,
                                      Logger logger)
        {
            _folderValidator = folderValidator;
            _scanner = scanner;
            _remover = remover;
            _clientService = clientService;
            _rootFolderService = rootFolderService;
            _fileIdentityProvider = fileIdentityProvider;
            _localizationService = localizationService;
            _logger = logger;
        }

        public CleanupState GetState()
        {
            return _state;
        }

        public CleanupPreview GetPreview(string scanId, List<string> downloadIds)
        {
            return _remover.GetPreview(GetScan(scanId), downloadIds);
        }

        public CleanupDefaults GetDefaults()
        {
            var defaults = new CleanupDefaults { LibraryFolders = _rootFolderService.All().Select(r => r.Path.GetCleanPath()).ToList() };

            if (!_fileIdentityProvider.IsSupported)
            {
                return defaults;
            }

            var downloads = _clientService.GetSnapshot().OutputFolders.Select(f => f.TrimEnd('/')).FirstOrDefault(f => GetFolders(f) != null);
            var parents = defaults.LibraryFolders.Select(Path.GetDirectoryName).Where(p => p != null).Distinct().ToList();

            // The client reports the folder of Sonarr's category. Use the one next to the library, it holds the other downloads too.
            var parent = downloads == null ? null : parents.FirstOrDefault(p => p != "/" && _folderValidator.IsInside(p, downloads));

            if (parent != null)
            {
                downloads = parent + "/" + downloads.Substring(parent.Length + 1).Split('/')[0];
            }

            defaults.DownloadsFolder = downloads;

            var known = defaults.LibraryFolders.Append(downloads).Where(f => f != null).ToList();

            defaults.OtherFolders = parents.Where(p => p != "/")
                .SelectMany(p => GetFolders(p) ?? new List<string>())
                .Distinct()
                .Where(f => !CleanupFileTypes.IsSystemFolder(Path.GetFileName(f)) && !Path.GetFileName(f).StartsWith('.'))
                .Where(f => !known.Any(k => k == f || _folderValidator.IsInside(k, f) || _folderValidator.IsInside(f, k)))
                .OrderBy(f => f)
                .ToList();

            return defaults;
        }

        public void Execute(ScanDownloadsCommand message)
        {
            Run(() =>
            {
                // Forget the previous result first, so a failed scan leaves nothing to act on
                _state = new CleanupState { IsScanning = true };
                _logger.ProgressInfo("Scanning downloads in {0}", message.DownloadsFolder);

                try
                {
                    var folders = _folderValidator.Resolve(message.DownloadsFolder, message.LibraryFolders);
                    var scan = _scanner.Scan(folders, p => _state = new CleanupState { IsScanning = true, Progress = p });

                    _state = new CleanupState { Scan = scan };
                    _logger.ProgressInfo("Scanned {0} downloads, {1} can be removed", scan.Downloads.Count, scan.Downloads.Count(d => d.CanRemove));
                }
                catch (Exception ex)
                {
                    _state = new CleanupState { Error = ex.Message };
                    throw new CommandFailedException(ex.Message, ex);
                }
            });
        }

        public void Execute(RemoveDownloadsCommand message)
        {
            Run(() =>
            {
                CleanupScan scan;

                try
                {
                    scan = GetScan(message.ScanId);
                }
                catch (DownloadCleanupException ex)
                {
                    throw new CommandFailedException(ex.Message, ex);
                }

                var results = new List<CleanupRemovalResult>();

                try
                {
                    var selected = scan.Downloads.Where(d => message.DownloadIds.Contains(d.Id)).ToList();

                    foreach (var download in selected)
                    {
                        // The root folders or recycle bin can have changed since the scan
                        var folders = _folderValidator.Resolve(scan.DownloadsFolder, scan.LibraryFolders);

                        if (folders.Downloads != scan.DownloadsFolder || !folders.Libraries.SequenceEqual(scan.LibraryFolders))
                        {
                            throw new DownloadCleanupException(_localizationService.GetLocalizedString("DownloadCleanupScanOutdated"));
                        }

                        _logger.ProgressInfo("Removing {0}", download.Id);

                        results.Add(_remover.Remove(download, folders, p => _state = new CleanupState { IsRemoving = true, Progress = p, Scan = scan, LastRemoval = results.ToList() }));
                    }

                    _logger.ProgressInfo("Removed {0} of {1} downloads", results.Count(r => r.IsRemoved), selected.Count);
                    _state = new CleanupState { Scan = GetRemaining(scan, results), LastRemoval = results };
                }
                catch (Exception ex)
                {
                    _state = new CleanupState { Error = ex.Message, Scan = GetRemaining(scan, results), LastRemoval = results };
                    throw new CommandFailedException(ex.Message, ex);
                }
            });
        }

        // Refused downloads stay in the list with the reason, and need a new scan before they can be tried again
        private static CleanupScan GetRemaining(CleanupScan scan, List<CleanupRemovalResult> results)
        {
            return new CleanupScan
            {
                Id = Guid.NewGuid().ToString("N"),
                ScannedAt = scan.ScannedAt,
                DownloadsFolder = scan.DownloadsFolder,
                LibraryFolders = scan.LibraryFolders,
                IsComplete = scan.IsComplete,
                Problems = scan.Problems,
                Downloads = scan.Downloads.Where(d => !results.Any(r => r.IsRemoved && r.Id == d.Id)).Select(d =>
                {
                    var problem = results.FirstOrDefault(r => r.Id == d.Id)?.Problem;

                    return problem == null ? d : new CleanupDownload
                    {
                        Id = d.Id,
                        Path = d.Path,
                        Status = CleanupStatus.NeedsChecking,
                        Size = d.Size,
                        BytesFreed = d.BytesFreed,
                        CanRemove = false,
                        Reasons = new List<CleanupReasonDetail> { problem },
                        Files = d.Files,
                        ClientItem = d.ClientItem
                    };
                }).ToList()
            };
        }

        private CleanupScan GetScan(string scanId)
        {
            var scan = _state.Scan;

            if (scan == null || scan.Id != scanId)
            {
                throw new DownloadCleanupException(_localizationService.GetLocalizedString("DownloadCleanupScanOutdated"));
            }

            return scan;
        }

        private void Run(Action action)
        {
            if (!_running.Wait(0))
            {
                throw new CommandFailedException(_localizationService.GetLocalizedString("DownloadCleanupBusy") ?? "Busy");
            }

            try
            {
                action();
            }
            finally
            {
                _running.Release();
            }
        }

        private List<string> GetFolders(string path)
        {
            try
            {
                return _fileIdentityProvider.GetEntries(path).Where(p => _fileIdentityProvider.GetIdentity(p) is { IsFolder: true }).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
