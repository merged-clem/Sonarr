using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Download;
using NzbDrone.Core.History;
using NzbDrone.Core.Localization;

namespace NzbDrone.Core.DownloadCleanup
{
    public class CleanupClientSnapshot
    {
        // Anything here means a download may be in a client without it being known
        public List<string> Problems { get; set; } = new();
        public List<CleanupClientItem> Items { get; set; } = new();
        public List<string> OutputFolders { get; set; } = new();

        // Where clients keep downloads until they're finished
        public List<string> IncompleteFolders { get; set; } = new();
    }

    public interface ICleanupClientService
    {
        CleanupClientSnapshot GetSnapshot();
        List<string> GetFilePaths(CleanupClientItem item);
        void RemoveWithData(CleanupClientItem item);
    }

    public class CleanupClientService : ICleanupClientService
    {
        private readonly IDownloadClientFactory _downloadClientFactory;
        private readonly IHistoryService _historyService;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        public CleanupClientService(IDownloadClientFactory downloadClientFactory,
                                    IHistoryService historyService,
                                    ILocalizationService localizationService,
                                    Logger logger)
        {
            _downloadClientFactory = downloadClientFactory;
            _historyService = historyService;
            _localizationService = localizationService;
            _logger = logger;
        }

        public CleanupClientSnapshot GetSnapshot()
        {
            var snapshot = new CleanupClientSnapshot();
            var definitions = _downloadClientFactory.All();

            if (definitions.Empty())
            {
                snapshot.Problems.Add(_localizationService.GetLocalizedString("DownloadCleanupNoClient"));
            }

            foreach (var definition in definitions.Where(d => !d.Enable))
            {
                snapshot.Problems.Add(Localize("DownloadCleanupClientDisabled", definition.Name));
            }

            var clients = _downloadClientFactory.GetAvailableProviders();

            // Enabled, but left out because the settings aren't valid
            foreach (var definition in definitions.Where(d => d.Enable && clients.All(c => c.Definition.Id != d.Id)))
            {
                snapshot.Problems.Add(Localize("DownloadCleanupClientUnreachable", definition.Name));
            }

            foreach (var client in clients)
            {
                AddClient(snapshot, client);
            }

            return snapshot;
        }

        public List<string> GetFilePaths(CleanupClientItem item)
        {
            return ((IListAllDownloads)GetClient(item)).GetDownloadFilePaths(item.DownloadId);
        }

        public void RemoveWithData(CleanupClientItem item)
        {
            GetClient(item).RemoveItem(new DownloadClientItem { DownloadId = item.DownloadId, Title = item.Title }, true);
        }

        private void AddClient(CleanupClientSnapshot snapshot, IDownloadClient client)
        {
            var name = client.Definition.Name;

            if (client is not IListAllDownloads listing)
            {
                snapshot.Problems.Add(Localize("DownloadCleanupClientUnsupported", name));
                AddOutputFolders(snapshot, client);
                return;
            }

            try
            {
                snapshot.Items.AddRange(listing.GetAllDownloads().Select(d => new CleanupClientItem
                {
                    ClientId = client.Definition.Id,
                    ClientName = name,
                    DownloadId = d.DownloadId,
                    Title = d.Title,
                    Category = d.Category,
                    IsOwn = IsOwn(d),
                    IsFinished = d.IsFinished,
                    IsSeeding = d.IsSeeding,
                    Ratio = d.Ratio,
                    Paths = d.Paths
                }));

                snapshot.OutputFolders.AddRange(client.GetStatus().OutputRootFolders.Select(f => f.FullPath));

                var incompleteFolder = listing.GetIncompleteFolder();

                if (incompleteFolder.IsNotNullOrWhiteSpace())
                {
                    snapshot.IncompleteFolders.Add(incompleteFolder);
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Unable to list the downloads in {0}", name);
                snapshot.Problems.Add(Localize("DownloadCleanupClientUnreachable", name));
            }
        }

        private void AddOutputFolders(CleanupClientSnapshot snapshot, IDownloadClient client)
        {
            try
            {
                snapshot.OutputFolders.AddRange(client.GetStatus().OutputRootFolders.Select(f => f.FullPath));
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Unable to get the output folder of {0}", client.Definition.Name);
            }
        }

        private bool IsOwn(ListedDownload download)
        {
            if (download.IsSonarrCategory)
            {
                return true;
            }

            // Other apps could use the same post-import category, and anything can be without one
            return (download.IsImportedCategory || download.Category.IsNullOrWhiteSpace()) &&
                   _historyService.FindByDownloadId(download.DownloadId).Any();
        }

        private IDownloadClient GetClient(CleanupClientItem item)
        {
            return _downloadClientFactory.GetAvailableProviders().Single(c => c.Definition.Id == item.ClientId);
        }

        private string Localize(string key, string clientName)
        {
            return _localizationService.GetLocalizedString(key, new Dictionary<string, object> { { "clientName", clientName } });
        }
    }
}
