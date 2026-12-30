using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Localization;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.DownloadCleanup
{
    public record CleanupFolders(string Downloads, List<string> Libraries, string RecycleBin);

    public interface ICleanupFolderValidator
    {
        CleanupFolders Resolve(string downloadsFolder, IEnumerable<string> libraryFolders);
        bool IsInside(string folder, string path);
        bool IsRealPathInside(string folder, string path);
    }

    public class CleanupFolderValidator : ICleanupFolderValidator
    {
        private readonly IFileIdentityProvider _fileIdentityProvider;
        private readonly IRootFolderService _rootFolderService;
        private readonly ISeriesService _seriesService;
        private readonly IConfigService _configService;
        private readonly ILocalizationService _localizationService;

        public CleanupFolderValidator(IFileIdentityProvider fileIdentityProvider,
                                      IRootFolderService rootFolderService,
                                      ISeriesService seriesService,
                                      IConfigService configService,
                                      ILocalizationService localizationService)
        {
            _fileIdentityProvider = fileIdentityProvider;
            _rootFolderService = rootFolderService;
            _seriesService = seriesService;
            _configService = configService;
            _localizationService = localizationService;
        }

        // Returns the folders with symbolic links and ".." resolved, or throws when they can't be used safely
        public CleanupFolders Resolve(string downloadsFolder, IEnumerable<string> libraryFolders)
        {
            if (!_fileIdentityProvider.IsSupported)
            {
                throw Error("DownloadCleanupInodesUnavailable");
            }

            var downloads = ResolveFolder(downloadsFolder);
            var libraries = (libraryFolders ?? Enumerable.Empty<string>()).Select(ResolveFolder).Distinct().ToList();

            if (libraries.Empty())
            {
                throw Error("DownloadCleanupNoLibraryFolder");
            }

            // Folders Sonarr manages are off limits, whether or not they were chosen to compare against
            var managed = _rootFolderService.All().Select(r => r.Path)
                .Concat(_seriesService.GetAllSeriesPaths().Values)
                .Where(p => p.IsNotNullOrWhiteSpace())
                .Select(_fileIdentityProvider.GetRealPath);

            foreach (var library in libraries.Concat(managed))
            {
                ThrowIfOverlapping(downloads, library);
            }

            string recycleBin = null;

            if (_configService.RecycleBin.IsNotNullOrWhiteSpace())
            {
                recycleBin = _fileIdentityProvider.GetRealPath(_configService.RecycleBin);
                ThrowIfOverlapping(downloads, recycleBin);

                if (libraries.Any(l => l == recycleBin || IsInside(recycleBin, l)))
                {
                    throw Error("DownloadCleanupLibraryIsRecycleBin", recycleBin);
                }
            }

            // A folder inside another one is already covered
            libraries.RemoveAll(l => libraries.Any(other => IsInside(other, l)));

            return new CleanupFolders(downloads, libraries, recycleBin);
        }

        public bool IsInside(string folder, string path)
        {
            return path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.Ordinal);
        }

        // True when the path is below the folder and nothing on the way to it is a symbolic link
        public bool IsRealPathInside(string folder, string path)
        {
            if (!IsInside(folder, path) || path.Split('/').Skip(1).Any(p => p is "" or "." or ".."))
            {
                return false;
            }

            for (var parent = Path.GetDirectoryName(path); parent != null; parent = Path.GetDirectoryName(parent))
            {
                if (_fileIdentityProvider.GetIdentity(parent) is not { IsFolder: true })
                {
                    return false;
                }
            }

            return true;
        }

        private string ResolveFolder(string path)
        {
            if (path.IsNullOrWhiteSpace() || !Path.IsPathRooted(path))
            {
                throw Error("DownloadCleanupFolderInvalid", path);
            }

            try
            {
                var realPath = _fileIdentityProvider.GetRealPath(path);

                if (_fileIdentityProvider.GetIdentity(realPath) is not { IsFolder: true } identity)
                {
                    throw Error("DownloadCleanupFolderInvalid", path);
                }

                if (identity.Inode == 0)
                {
                    throw Error("DownloadCleanupInodesUnavailable");
                }

                return realPath;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw Error("DownloadCleanupFolderInvalid", path);
            }
        }

        private void ThrowIfOverlapping(string downloads, string other)
        {
            if (downloads == other || IsInside(downloads, other) || IsInside(other, downloads))
            {
                throw Error("DownloadCleanupFoldersOverlap", other);
            }
        }

        private DownloadCleanupException Error(string key, string path = null)
        {
            return new DownloadCleanupException(_localizationService.GetLocalizedString(key, new Dictionary<string, object> { { "path", path ?? string.Empty } }) ?? key);
        }
    }
}
