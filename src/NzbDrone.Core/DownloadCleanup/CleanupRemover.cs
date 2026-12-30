using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Localization;

namespace NzbDrone.Core.DownloadCleanup
{
    public interface ICleanupRemover
    {
        CleanupPreview GetPreview(CleanupScan scan, List<string> downloadIds);
        CleanupRemovalResult Remove(CleanupDownload download, CleanupFolders folders, Action<CleanupProgress> onProgress);
    }

    // The scan only decides what is offered. Everything it found is checked again here before anything is deleted.
    public class CleanupRemover : ICleanupRemover
    {
        private readonly IFileIdentityProvider _fileIdentityProvider;
        private readonly ICleanupFolderValidator _folderValidator;
        private readonly ICleanupScanner _scanner;
        private readonly ICleanupClientService _clientService;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        public CleanupRemover(IFileIdentityProvider fileIdentityProvider,
                              ICleanupFolderValidator folderValidator,
                              ICleanupScanner scanner,
                              ICleanupClientService clientService,
                              ILocalizationService localizationService,
                              Logger logger)
        {
            _fileIdentityProvider = fileIdentityProvider;
            _folderValidator = folderValidator;
            _scanner = scanner;
            _clientService = clientService;
            _localizationService = localizationService;
            _logger = logger;
        }

        // How long to wait for a client to delete the files, it does so in the background
        public TimeSpan ClientTimeout { get; set; } = TimeSpan.FromSeconds(60);

        public CleanupPreview GetPreview(CleanupScan scan, List<string> downloadIds)
        {
            var selected = scan.Downloads.Where(d => downloadIds.Contains(d.Id)).ToList();
            var preview = new CleanupPreview
            {
                Downloads = selected.Where(d => d.CanRemove).ToList(),
                Refused = selected.Where(d => !d.CanRemove).ToList()
            };

            // Links can have been added since the scan, for example by an import
            preview.BytesFreed = CleanupSizes.GetBytesFreed(preview.Downloads.SelectMany(d => d.Files).Select(GetCurrentIdentity).Where(i => i != null));

            return preview;
        }

        public CleanupRemovalResult Remove(CleanupDownload download, CleanupFolders folders, Action<CleanupProgress> onProgress)
        {
            var result = new CleanupRemovalResult { Id = download.Id, FilesTotal = download.Files.Count };

            try
            {
                if (!download.CanRemove)
                {
                    throw new DownloadCleanupException(download.Reasons.FirstOrDefault() ?? Reason(CleanupReason.Changed, download.Path));
                }

                var verified = Verify(download, folders, onProgress);
                var clientFiles = VerifyClient(download, verified);

                if (download.ClientItem != null)
                {
                    RemoveFromClient(download, folders, verified, clientFiles, result);
                }

                DeleteFiles(download, folders, verified.Where(f => !clientFiles.Contains(f.File.Path)).ToList(), result);
                DeleteEmptyFolders(download, folders);

                result.IsRemoved = true;
            }
            catch (DownloadCleanupException ex)
            {
                _logger.Warn("Not removing {0}: {1}", download.Path, ex.Message);
                result.Problem = ex.Reason;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to remove {0}", download.Path);
                result.Problem = Reason(CleanupReason.DeleteFailed, ex.Message);
            }

            return result;
        }

        private List<VerifiedFile> Verify(CleanupDownload download, CleanupFolders folders, Action<CleanupProgress> onProgress)
        {
            var current = _scanner.GetFiles(download.Path);

            if (!current.Select(f => f.Path).ToHashSet().SetEquals(download.Files.Select(f => f.Path)))
            {
                throw Refuse(CleanupReason.Changed, download.Path);
            }

            if (!download.Files.Any(f => f.IsVerified) || download.Files.Any(f => !f.IsVerified && f.Status != CleanupFileStatus.Extra))
            {
                throw Refuse(CleanupReason.Changed, download.Path);
            }

            var verified = new List<VerifiedFile>();

            foreach (var file in download.Files)
            {
                onProgress(new CleanupProgress { Path = file.Path, Checked = verified.Count, Total = download.Files.Count });
                verified.Add(Verify(file, folders));
            }

            return verified;
        }

        private VerifiedFile Verify(CleanupFile file, CleanupFolders folders)
        {
            var identity = GetDownloadIdentity(file, folders);

            if (file.Status == CleanupFileStatus.Extra)
            {
                return new VerifiedFile(file, identity, null);
            }

            var libraryIdentity = GetLibraryIdentity(file, identity, folders);

            if (file.Status == CleanupFileStatus.Copy)
            {
                using (var downloadStream = FileContentComparer.Open(file.Path))
                using (var libraryStream = FileContentComparer.Open(file.LibraryPath))
                {
                    if (!FileContentComparer.AreIdentical(downloadStream, libraryStream))
                    {
                        throw Refuse(CleanupReason.LibraryChanged, file.LibraryPath);
                    }
                }

                // Neither may have been written to or replaced while they were compared
                if (GetDownloadIdentity(file, folders) != identity || GetLibraryIdentity(file, identity, folders) != libraryIdentity)
                {
                    throw Refuse(CleanupReason.Changed, file.Path);
                }
            }

            return new VerifiedFile(file, identity, libraryIdentity);
        }

        private FileIdentity GetDownloadIdentity(CleanupFile file, CleanupFolders folders)
        {
            if (!_folderValidator.IsRealPathInside(folders.Downloads, file.Path) ||
                folders.Libraries.Any(l => _folderValidator.IsInside(l, file.Path)))
            {
                throw Refuse(CleanupReason.OutsideDownloads, file.Path);
            }

            var identity = _fileIdentityProvider.GetIdentity(file.Path);

            if (identity is not { IsFile: true } || !identity.HasSameContents(file.Identity))
            {
                throw Refuse(CleanupReason.Changed, file.Path);
            }

            return identity;
        }

        private FileIdentity GetLibraryIdentity(CleanupFile file, FileIdentity identity, CleanupFolders folders)
        {
            if (!folders.Libraries.Any(l => _folderValidator.IsRealPathInside(l, file.LibraryPath)))
            {
                throw Refuse(CleanupReason.LibraryChanged, file.LibraryPath);
            }

            var libraryIdentity = _fileIdentityProvider.GetIdentity(file.LibraryPath);
            var isLinked = identity.IsSameFile(libraryIdentity);

            // A link needs a second name on disk, a copy needs to be a different file. Otherwise it's the last one.
            if (libraryIdentity is not { IsFile: true } ||
                libraryIdentity.Size != identity.Size ||
                isLinked != (file.Status == CleanupFileStatus.Linked) ||
                (isLinked && libraryIdentity.LinkCount < 2))
            {
                throw Refuse(CleanupReason.LibraryChanged, file.LibraryPath);
            }

            return libraryIdentity;
        }

        // Comparing can take minutes, so make sure nothing changed since. Links come and go as files are deleted.
        private void VerifyUnchanged(VerifiedFile verified, CleanupFolders folders, bool allowLinkChanges)
        {
            var identity = GetDownloadIdentity(verified.File, folders);

            if (!allowLinkChanges && identity != verified.Identity)
            {
                throw Refuse(CleanupReason.Changed, verified.File.Path);
            }

            if (verified.LibraryIdentity != null)
            {
                var libraryIdentity = GetLibraryIdentity(verified.File, identity, folders);

                if (allowLinkChanges ? !libraryIdentity.HasSameContents(verified.LibraryIdentity) : libraryIdentity != verified.LibraryIdentity)
                {
                    throw Refuse(CleanupReason.LibraryChanged, verified.File.LibraryPath);
                }
            }
        }

        // Asks the client again who holds the download, and returns the files it would delete
        private HashSet<string> VerifyClient(CleanupDownload download, List<VerifiedFile> verified)
        {
            var matcher = new CleanupClientMatcher(_clientService.GetSnapshot(), _fileIdentityProvider, _localizationService);
            var reasons = matcher.Match(download, out var item);

            if (reasons.Any())
            {
                throw new DownloadCleanupException(reasons.First());
            }

            if (item?.ClientId != download.ClientItem?.ClientId || item?.DownloadId != download.ClientItem?.DownloadId)
            {
                throw Refuse(CleanupReason.OwnershipUnclear, download.Path, "DownloadCleanupClientChanged");
            }

            var clientFiles = new HashSet<string>();

            if (item == null)
            {
                return clientFiles;
            }

            List<string> paths;

            try
            {
                paths = _clientService.GetFilePaths(item);
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Unable to list the files of {0}", item.Title);
                throw Refuse(CleanupReason.ClientUnavailable, download.Path, "DownloadCleanupClientUnreachable", item.ClientName);
            }

            foreach (var path in paths)
            {
                var realPath = _fileIdentityProvider.GetRealPath(path);
                var identity = _fileIdentityProvider.GetIdentity(realPath);

                // Files that were not selected for download don't exist
                if (identity == null)
                {
                    continue;
                }

                var file = verified.FirstOrDefault(f => f.File.Path.Normalize() == realPath.Normalize());

                if (file == null || !file.Identity.IsSameFile(identity))
                {
                    throw Refuse(CleanupReason.ClientFilesDiffer, path, "DownloadCleanupClientFilesDiffer", item.ClientName);
                }

                clientFiles.Add(file.File.Path);
            }

            if (clientFiles.Empty())
            {
                throw Refuse(CleanupReason.ClientFilesDiffer, download.Path, "DownloadCleanupClientFilesDiffer", item.ClientName);
            }

            return clientFiles;
        }

        private void RemoveFromClient(CleanupDownload download, CleanupFolders folders, List<VerifiedFile> verified, HashSet<string> clientFiles, CleanupRemovalResult result)
        {
            verified.ForEach(f => VerifyUnchanged(f, folders, false));

            _logger.Info("Removing {0} with its files from {1}", download.Path, download.ClientItem.ClientName);
            _clientService.RemoveWithData(download.ClientItem);

            var stopAt = DateTime.UtcNow + ClientTimeout;
            var remaining = clientFiles.ToList();

            while (true)
            {
                remaining.RemoveAll(p => _fileIdentityProvider.GetIdentity(p) == null);

                if (remaining.Empty() || DateTime.UtcNow >= stopAt)
                {
                    break;
                }

                Thread.Sleep(200);
            }

            result.FilesDeleted = clientFiles.Count - remaining.Count;
            result.BytesFreed = CleanupSizes.GetBytesFreed(verified.Where(f => clientFiles.Contains(f.File.Path) && !remaining.Contains(f.File.Path)).Select(f => f.Identity));

            if (remaining.Any())
            {
                throw Refuse(CleanupReason.DeleteFailed, remaining.First(), "DownloadCleanupClientLeftFiles", download.ClientItem.ClientName);
            }
        }

        private void DeleteFiles(CleanupDownload download, CleanupFolders folders, List<VerifiedFile> files, CleanupRemovalResult result)
        {
            // Check all of them before the first one goes
            files.ForEach(f => VerifyUnchanged(f, folders, download.ClientItem != null));

            foreach (var file in files.OrderBy(f => f.File.Status == CleanupFileStatus.Extra))
            {
                VerifyUnchanged(file, folders, true);

                var identity = _fileIdentityProvider.GetIdentity(file.File.Path);

                _logger.Info("Deleting {0}, also in the library: {1}", file.File.Path, file.File.LibraryPath ?? "no");
                _fileIdentityProvider.DeleteFile(file.File.Path);

                result.FilesDeleted++;
                result.BytesFreed += CleanupSizes.GetBytesFreed(new[] { identity });
            }
        }

        private void DeleteEmptyFolders(CleanupDownload download, CleanupFolders folders)
        {
            try
            {
                DeleteEmptyFolder(download.Path, folders);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Warn(ex, "Unable to remove the empty folder {0}", download.Path);
            }
        }

        private void DeleteEmptyFolder(string path, CleanupFolders folders)
        {
            if (!_folderValidator.IsRealPathInside(folders.Downloads, path) || _fileIdentityProvider.GetIdentity(path) is not { IsFolder: true })
            {
                return;
            }

            foreach (var entry in _fileIdentityProvider.GetEntries(path))
            {
                DeleteEmptyFolder(entry, folders);
            }

            if (_fileIdentityProvider.GetEntries(path).Empty())
            {
                _fileIdentityProvider.DeleteEmptyFolder(path);
            }
        }

        private FileIdentity GetCurrentIdentity(CleanupFile file)
        {
            try
            {
                return _fileIdentityProvider.GetIdentity(file.Path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        private DownloadCleanupException Refuse(CleanupReason reason, string path, string key = null, string clientName = null)
        {
            return new DownloadCleanupException(Reason(reason, path, key, clientName));
        }

        private CleanupReasonDetail Reason(CleanupReason reason, string path, string key = null, string clientName = null)
        {
            return new CleanupReasonDetail
            {
                Reason = reason,
                Message = _localizationService.GetLocalizedString(key ?? "DownloadCleanupReason" + reason, new Dictionary<string, object>
                {
                    { "path", path },
                    { "clientName", clientName ?? string.Empty }
                })
            };
        }

        private record VerifiedFile(CleanupFile File, FileIdentity Identity, FileIdentity LibraryIdentity);
    }
}
