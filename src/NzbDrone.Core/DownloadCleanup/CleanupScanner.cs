using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Localization;

namespace NzbDrone.Core.DownloadCleanup
{
    public interface ICleanupScanner
    {
        CleanupScan Scan(CleanupFolders folders, Action<CleanupProgress> onProgress, bool compareContents = true);
        List<CleanupFile> GetFiles(string path);
        string FindCopy(CleanupFile file);
    }

    // Read only: never moves, changes or deletes anything
    public class CleanupScanner : ICleanupScanner
    {
        private readonly IFileIdentityProvider _fileIdentityProvider;
        private readonly ICleanupClientService _clientService;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        public CleanupScanner(IFileIdentityProvider fileIdentityProvider,
                              ICleanupClientService clientService,
                              ILocalizationService localizationService,
                              Logger logger)
        {
            _fileIdentityProvider = fileIdentityProvider;
            _clientService = clientService;
            _localizationService = localizationService;
            _logger = logger;
        }

        // Comparing contents reads whole files. Without it a file that could be a copy is not in the library,
        // with the files to compare it to, see FindCopy.
        public CleanupScan Scan(CleanupFolders folders, Action<CleanupProgress> onProgress, bool compareContents = true)
        {
            var scan = new CleanupScan
            {
                Id = Guid.NewGuid().ToString("N"),
                DownloadsFolder = folders.Downloads,
                LibraryFolders = folders.Libraries,
                IsComplete = true
            };

            var library = new LibraryIndex();

            foreach (var folder in folders.Libraries)
            {
                IndexLibrary(folder, folders, library, scan, onProgress);
            }

            var snapshot = _clientService.GetSnapshot();
            scan.Client = snapshot;

            var matcher = new CleanupClientMatcher(snapshot, _fileIdentityProvider, _localizationService);
            var clientPaths = matcher.Paths.Concat(snapshot.OutputFolders.Select(f => _fileIdentityProvider.GetRealPath(f).TrimEnd('/') + "/.")).ToList();

            ThrowIfInLibrary(folders.Downloads, _fileIdentityProvider.GetIdentity(folders.Downloads), library);
            AddDownloads(folders.Downloads, folders, clientPaths, library, scan);

            var total = scan.Downloads.Sum(d => d.Files.Count);
            var number = 0;

            foreach (var download in scan.Downloads)
            {
                foreach (var file in download.Files)
                {
                    onProgress(new CleanupProgress { Path = file.Path, Checked = number++, Total = total });
                    Classify(file, library, scan, compareContents);
                }

                Evaluate(download, matcher);
            }

            if (!scan.IsComplete)
            {
                foreach (var download in scan.Downloads)
                {
                    AddReason(download, CleanupReason.ScanIncomplete, "DownloadCleanupReasonScanIncomplete");
                    download.CanRemove = false;
                }
            }

            scan.ScannedAt = DateTime.UtcNow;

            return scan;
        }

        // Every file below the path, anything that can't be read is included as unreadable
        public List<CleanupFile> GetFiles(string path)
        {
            var files = new List<CleanupFile>();
            AddFiles(path, path, files, null);

            return files;
        }

        private void IndexLibrary(string folder, CleanupFolders folders, LibraryIndex library, CleanupScan scan, Action<CleanupProgress> onProgress)
        {
            try
            {
                library.AddFolder(_fileIdentityProvider.GetIdentity(folder));

                foreach (var path in _fileIdentityProvider.GetEntries(folder))
                {
                    var identity = _fileIdentityProvider.GetIdentity(path);

                    if (identity == null)
                    {
                        continue;
                    }

                    if (identity.IsFolder)
                    {
                        // Files in a recycle bin are about to disappear, so they don't count as a copy
                        if (path != folders.RecycleBin && !CleanupFileTypes.IsSystemFolder(Path.GetFileName(path)))
                        {
                            IndexLibrary(path, folders, library, scan, onProgress);
                        }
                    }
                    else if (identity.IsFile && !CleanupFileTypes.IsIncomplete(path))
                    {
                        library.AddFile(path, identity);
                        onProgress(new CleanupProgress { Path = path, Checked = library.Count });
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AddProblem(scan, folder, ex);
            }
        }

        private void AddDownloads(string folder, CleanupFolders folders, List<string> clientPaths, LibraryIndex library, CleanupScan scan)
        {
            foreach (var path in _fileIdentityProvider.GetEntries(folder).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                if (CleanupFileTypes.IsSystemFolder(Path.GetFileName(path)))
                {
                    continue;
                }

                // A folder that holds several downloads, such as the one for a category
                if (clientPaths.Any(p => p.StartsWith(path + "/", StringComparison.Ordinal)) &&
                    !clientPaths.Contains(path) &&
                    _fileIdentityProvider.GetIdentity(path) is { IsFolder: true } identity)
                {
                    ThrowIfInLibrary(path, identity, library);

                    try
                    {
                        AddDownloads(path, folders, clientPaths, library, scan);
                        continue;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        _logger.Warn(ex, "Unable to read {0}", path);
                    }
                }

                var download = new CleanupDownload
                {
                    Id = path.Substring(folders.Downloads.TrimEnd('/').Length + 1),
                    Path = path
                };

                AddFiles(path, path, download.Files, library);
                scan.Downloads.Add(download);
            }
        }

        private void AddFiles(string root, string path, List<CleanupFile> files, LibraryIndex library)
        {
            var file = new CleanupFile
            {
                Path = path,
                RelativePath = path == root ? Path.GetFileName(path) : path.Substring(root.Length + 1),
                Status = CleanupFileStatus.Unreadable
            };

            try
            {
                file.Identity = _fileIdentityProvider.GetIdentity(path);

                if (file.Identity is { IsFolder: true })
                {
                    if (library != null)
                    {
                        ThrowIfInLibrary(path, file.Identity, library);
                    }

                    foreach (var entry in _fileIdentityProvider.GetEntries(path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                    {
                        AddFiles(root, entry, files, library);
                    }

                    return;
                }

                if (file.Identity != null)
                {
                    file.Size = file.Identity.Size;
                    file.Status = CleanupFileStatus.Unverified;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Warn(ex, "Unable to read {0}", path);
            }

            files.Add(file);
        }

        // The same folder can be mounted twice. Its files would then look like library copies of themselves.
        private void ThrowIfInLibrary(string path, FileIdentity identity, LibraryIndex library)
        {
            if (library.HasFolder(identity))
            {
                throw new DownloadCleanupException(Localize("DownloadCleanupFoldersOverlap", path) ?? path);
            }
        }

        // The library file with the same contents, or null. Only for files from a scan that didn't compare contents.
        public string FindCopy(CleanupFile file)
        {
            foreach (var candidate in file.SameSizeLibraryPaths)
            {
                try
                {
                    using var downloadStream = FileContentComparer.Open(file.Path);
                    using var libraryStream = FileContentComparer.Open(candidate);

                    if (FileContentComparer.AreIdentical(downloadStream, libraryStream))
                    {
                        return candidate;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _logger.Warn(ex, "Unable to compare {0} with {1}", file.Path, candidate);
                }
            }

            return null;
        }

        private void Classify(CleanupFile file, LibraryIndex library, CleanupScan scan, bool compareContents)
        {
            if (file.Status == CleanupFileStatus.Unreadable)
            {
                return;
            }

            if (!file.Identity.IsFile)
            {
                file.Status = CleanupFileStatus.SymbolicLink;
                return;
            }

            if (CleanupFileTypes.IsIncomplete(file.Path))
            {
                file.Status = CleanupFileStatus.Incomplete;
                return;
            }

            if (CleanupFileTypes.IsArchive(file.Path))
            {
                file.Status = CleanupFileStatus.Archive;
                return;
            }

            if (file.Identity.Inode == 0)
            {
                return;
            }

            var linkedPath = library.FindLinked(file.Identity);

            if (linkedPath != null)
            {
                // With a single name on disk both paths lead to the only copy
                file.Status = file.Identity.LinkCount > 1 ? CleanupFileStatus.Linked : CleanupFileStatus.Unverified;
                file.LibraryPath = linkedPath;
                return;
            }

            if (CleanupFileTypes.IsExtra(file.RelativePath, file.Size))
            {
                file.Status = CleanupFileStatus.Extra;
                return;
            }

            file.Status = CleanupFileStatus.NotInLibrary;

            if (file.Size == 0)
            {
                return;
            }

            if (!compareContents)
            {
                file.SameSizeLibraryPaths = library.FindBySize(file.Size).ToList();
                return;
            }

            foreach (var candidate in library.FindBySize(file.Size))
            {
                try
                {
                    using var downloadStream = FileContentComparer.Open(file.Path);

                    try
                    {
                        using var libraryStream = FileContentComparer.Open(candidate);

                        if (FileContentComparer.AreIdentical(downloadStream, libraryStream))
                        {
                            file.Status = CleanupFileStatus.Copy;
                            file.LibraryPath = candidate;
                            return;
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        AddProblem(scan, candidate, ex);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _logger.Warn(ex, "Unable to read {0}", file.Path);
                    file.Status = CleanupFileStatus.Unreadable;
                    return;
                }
            }
        }

        private void Evaluate(CleanupDownload download, CleanupClientMatcher matcher)
        {
            var files = download.Files;
            var largestVerifiedVideo = files.Where(f => f.IsVerified && CleanupFileTypes.IsVideo(f.Path)).Select(f => f.Size).DefaultIfEmpty().Max();

            foreach (var file in files.Where(f => f.Status == CleanupFileStatus.NotInLibrary && CleanupFileTypes.IsSample(f.RelativePath, f.Size, largestVerifiedVideo)))
            {
                file.Status = CleanupFileStatus.Extra;
            }

            AddFileReason(download, CleanupFileStatus.Unreadable, CleanupReason.Unreadable, "DownloadCleanupReasonUnreadable");
            AddFileReason(download, CleanupFileStatus.SymbolicLink, CleanupReason.SymbolicLink, "DownloadCleanupReasonSymbolicLink");
            AddFileReason(download, CleanupFileStatus.Archive, CleanupReason.Archive, "DownloadCleanupReasonArchive");
            AddFileReason(download, CleanupFileStatus.Unverified, CleanupReason.Unverified, "DownloadCleanupReasonUnverified");

            if (files.All(f => f.Status is not (CleanupFileStatus.Archive or CleanupFileStatus.Incomplete or CleanupFileStatus.Unreadable) && !CleanupFileTypes.IsVideo(f.Path)))
            {
                AddReason(download, CleanupReason.NoVideo, "DownloadCleanupReasonNoVideo");
            }

            var needsChecking = download.Reasons.Any();

            AddFileReason(download, CleanupFileStatus.Incomplete, CleanupReason.Incomplete, "DownloadCleanupReasonIncomplete");

            download.Reasons.AddRange(matcher.Match(download, out var clientItem));
            download.ClientItem = clientItem;

            var isDownloading = download.Reasons.Any(r => r.Reason is CleanupReason.Incomplete or CleanupReason.ClientNotFinished);

            if (!isDownloading)
            {
                AddFileReason(download,
                    CleanupFileStatus.NotInLibrary,
                    CleanupReason.MissingFromLibrary,
                    files.Count(f => f.Status == CleanupFileStatus.NotInLibrary) == 1 ? "DownloadCleanupReasonMissingOne" : "DownloadCleanupReasonMissing");
            }

            download.Size = files.Sum(f => f.Size);
            download.BytesFreed = CleanupSizes.GetBytesFreed(files.Where(f => f.Identity is { IsFile: true }).Select(f => f.Identity));
            download.CanRemove = download.Reasons.Empty() && largestVerifiedVideo > 0 && files.All(f => f.IsVerified || f.Status == CleanupFileStatus.Extra);

            if (isDownloading)
            {
                download.Status = CleanupStatus.Downloading;
            }
            else if (needsChecking)
            {
                download.Status = CleanupStatus.NeedsChecking;
            }
            else if (files.Any(f => f.Status == CleanupFileStatus.NotInLibrary))
            {
                download.Status = CleanupStatus.NotInLibrary;
            }
            else
            {
                download.Status = files.Any(f => f.Status == CleanupFileStatus.Copy) ? CleanupStatus.Copy : CleanupStatus.Linked;
            }
        }

        private void AddFileReason(CleanupDownload download, CleanupFileStatus status, CleanupReason reason, string key)
        {
            var matching = download.Files.Where(f => f.Status == status).ToList();

            if (matching.Any())
            {
                download.Reasons.Add(new CleanupReasonDetail
                {
                    Reason = reason,
                    Message = _localizationService.GetLocalizedString(key, new Dictionary<string, object>
                    {
                        { "count", matching.Count },
                        { "total", download.Files.Count },
                        { "file", matching.First().RelativePath }
                    })
                });
            }
        }

        private void AddReason(CleanupDownload download, CleanupReason reason, string key)
        {
            download.Reasons.Add(new CleanupReasonDetail { Reason = reason, Message = _localizationService.GetLocalizedString(key) });
        }

        private void AddProblem(CleanupScan scan, string path, Exception ex)
        {
            _logger.Warn(ex, "Unable to read {0}", path);
            scan.IsComplete = false;
            scan.Problems.Add(Localize("DownloadCleanupLibraryUnreadable", path));
        }

        private string Localize(string key, string path)
        {
            return _localizationService.GetLocalizedString(key, new Dictionary<string, object> { { "path", path } });
        }

        private class LibraryIndex
        {
            private readonly Dictionary<(ulong Device, ulong Inode), string> _byInode = new();
            private readonly Dictionary<long, List<string>> _bySize = new();
            private readonly HashSet<(ulong Device, ulong Inode)> _folders = new();

            public int Count { get; private set; }

            public void AddFolder(FileIdentity identity)
            {
                if (identity != null)
                {
                    _folders.Add((identity.Device, identity.Inode));
                }
            }

            public void AddFile(string path, FileIdentity identity)
            {
                Count++;

                // One name is enough for data that has several in the library
                if (_byInode.TryAdd((identity.Device, identity.Inode), path))
                {
                    if (!_bySize.TryGetValue(identity.Size, out var paths))
                    {
                        _bySize[identity.Size] = paths = new List<string>();
                    }

                    paths.Add(path);
                }
            }

            public bool HasFolder(FileIdentity identity)
            {
                return identity != null && _folders.Contains((identity.Device, identity.Inode));
            }

            public string FindLinked(FileIdentity identity)
            {
                return _byInode.GetValueOrDefault((identity.Device, identity.Inode));
            }

            public IEnumerable<string> FindBySize(long size)
            {
                return _bySize.TryGetValue(size, out var paths) ? paths : Enumerable.Empty<string>();
            }
        }
    }
}
