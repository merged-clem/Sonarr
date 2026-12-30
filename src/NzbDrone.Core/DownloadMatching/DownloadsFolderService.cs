using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Download;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.Localization;

namespace NzbDrone.Core.DownloadMatching
{
    public interface IDownloadsFolderService
    {
        DownloadsFolderStatus GetStatus(string chosenFolder);
    }

    // Finds the downloads folder, or says what has to be set up before it can be read
    public class DownloadsFolderService : IDownloadsFolderService
    {
        private readonly IDownloadCleanupService _cleanupService;
        private readonly ICleanupClientService _clientService;
        private readonly IDownloadClientFactory _downloadClientFactory;
        private readonly IFileIdentityProvider _fileIdentityProvider;
        private readonly ILocalizationService _localizationService;

        public DownloadsFolderService(IDownloadCleanupService cleanupService,
                                      ICleanupClientService clientService,
                                      IDownloadClientFactory downloadClientFactory,
                                      IFileIdentityProvider fileIdentityProvider,
                                      ILocalizationService localizationService)
        {
            _cleanupService = cleanupService;
            _clientService = clientService;
            _downloadClientFactory = downloadClientFactory;
            _fileIdentityProvider = fileIdentityProvider;
            _localizationService = localizationService;
        }

        public DownloadsFolderStatus GetStatus(string chosenFolder)
        {
            if (!_fileIdentityProvider.IsSupported)
            {
                return Problem(DownloadsFolderProblem.Other, null, "DownloadMatchUnsupported");
            }

            if (chosenFolder.IsNotNullOrWhiteSpace())
            {
                return CheckFolder(chosenFolder.Trim(), "DownloadMatchChosenFolderUnreadable");
            }

            var suggested = _cleanupService.GetDefaults().DownloadsFolder;

            if (suggested.IsNotNullOrWhiteSpace())
            {
                return CheckFolder(suggested, "DownloadMatchClientFolderUnreadable");
            }

            if (_downloadClientFactory.All().None(d => d.Enable))
            {
                return Problem(DownloadsFolderProblem.NoClient, null, "DownloadMatchNoClient");
            }

            var snapshot = _clientService.GetSnapshot();
            var reported = snapshot.OutputFolders.FirstOrDefault(f => f.IsNotNullOrWhiteSpace());

            if (reported != null)
            {
                return CheckFolder(reported, "DownloadMatchClientFolderUnreadable");
            }

            return new DownloadsFolderStatus
            {
                Problem = DownloadsFolderProblem.ClientUnavailable,
                Message = _localizationService.GetLocalizedString("DownloadMatchClientUnavailable", new Dictionary<string, object>
                {
                    { "clients", _downloadClientFactory.All().Where(d => d.Enable).Select(d => d.Name).Join(", ") }
                })
            };
        }

        private DownloadsFolderStatus CheckFolder(string path, string unreadableKey)
        {
            try
            {
                var realPath = _fileIdentityProvider.GetRealPath(path);

                if (!Path.IsPathRooted(path) || _fileIdentityProvider.GetIdentity(realPath) is not { IsFolder: true })
                {
                    return Problem(DownloadsFolderProblem.NotReadable, path, unreadableKey);
                }

                // An unmounted folder often exists, but is empty. Nothing can be said about downloads then.
                return _fileIdentityProvider.GetEntries(realPath).Empty()
                    ? Problem(DownloadsFolderProblem.Empty, path, "DownloadMatchFolderEmpty")
                    : new DownloadsFolderStatus { Path = path };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Problem(DownloadsFolderProblem.NotReadable, path, unreadableKey);
            }
        }

        private DownloadsFolderStatus Problem(DownloadsFolderProblem problem, string path, string key)
        {
            return new DownloadsFolderStatus
            {
                Path = path,
                Problem = problem,
                Message = _localizationService.GetLocalizedString(key, new Dictionary<string, object> { { "path", path ?? string.Empty } })
            };
        }
    }
}
