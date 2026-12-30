using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Localization;

namespace NzbDrone.Core.DownloadCleanup
{
    // Which item in a download client, if any, holds a download on disk
    public class CleanupClientMatcher
    {
        private readonly List<Location> _locations;
        private readonly List<string> _problems;
        private readonly IFileIdentityProvider _fileIdentityProvider;
        private readonly ILocalizationService _localizationService;

        public CleanupClientMatcher(CleanupClientSnapshot snapshot, IFileIdentityProvider fileIdentityProvider, ILocalizationService localizationService)
        {
            _fileIdentityProvider = fileIdentityProvider;
            _localizationService = localizationService;
            _problems = snapshot.Problems.ToList();
            _locations = snapshot.Items.SelectMany(i => i.Paths.Select(p => GetLocation(i, p))).ToList();

            foreach (var client in _locations.Where(l => l.Item.IsFinished).GroupBy(l => l.Item.ClientName))
            {
                // Most likely a missing remote path mapping. Without it everything would look like it's not in the client.
                if (client.All(l => l.Identity == null))
                {
                    _problems.Add(Localize("DownloadCleanupClientPathsMissing", client.First()));
                }
            }
        }

        public IEnumerable<string> Paths => _locations.Select(l => l.Path);

        public List<CleanupReasonDetail> Match(CleanupDownload download, out CleanupClientItem item)
        {
            item = null;

            var downloadLocation = GetLocation(null, download.Path);
            var matches = _locations.Where(l => IsOverlapping(l.Path, download.Path) || IsSamePlace(l, downloadLocation)).ToList();
            var hasSeveral = matches.Select(m => (m.Item.ClientId, m.Item.DownloadId)).Distinct().Count() > 1;

            if (_problems.Any())
            {
                // Another client could have it too, but what this one says about it is still true
                item = hasSeveral ? null : matches.FirstOrDefault()?.Item;

                return Reasons(CleanupReason.ClientUnavailable, string.Join(" ", _problems));
            }

            if (hasSeveral)
            {
                return Reasons(CleanupReason.SeveralClientItems, Localize("DownloadCleanupSeveralClientItems", matches.First()));
            }

            if (matches.Empty())
            {
                // Not found on disk by its path, but the name is the same
                var names = download.Files.Select(f => Path.GetFileName(f.Path)).Append(Path.GetFileName(download.Path)).ToHashSet();
                var sameName = _locations.FirstOrDefault(l => l.Identity == null && names.Contains(Path.GetFileName(l.Path)));

                return sameName == null
                    ? new List<CleanupReasonDetail>()
                    : Reasons(CleanupReason.OwnershipUnclear, Localize("DownloadCleanupClientPathDiffers", sameName));
            }

            item = matches.First().Item;

            if (!item.IsFinished)
            {
                return Reasons(CleanupReason.ClientNotFinished, Localize("DownloadCleanupClientNotFinished", matches.First()));
            }

            if (!item.IsOwn)
            {
                return item.Category.IsNullOrWhiteSpace()
                    ? Reasons(CleanupReason.OwnershipUnclear, Localize("DownloadCleanupClientNoCategory", matches.First()))
                    : Reasons(CleanupReason.OtherCategory, Localize("DownloadCleanupClientOtherCategory", matches.First()));
            }

            return new List<CleanupReasonDetail>();
        }

        private Location GetLocation(CleanupClientItem item, string path)
        {
            var realPath = _fileIdentityProvider.GetRealPath(path).TrimEnd('/');
            var folders = new List<FileIdentity>();

            for (var folder = Path.GetDirectoryName(realPath); folder != null; folder = Path.GetDirectoryName(folder))
            {
                folders.Add(GetIdentity(folder));
            }

            return new Location(item, realPath, GetIdentity(realPath), folders);
        }

        private FileIdentity GetIdentity(string path)
        {
            try
            {
                return _fileIdentityProvider.GetIdentity(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        // The client can use another path to get to the same folder, for example when it's mounted twice
        private static bool IsSamePlace(Location first, Location second)
        {
            if (first.Identity == null || second.Identity == null)
            {
                return false;
            }

            if (first.Identity.IsFolder && second.Folders.Append(second.Identity).Any(first.Identity.IsSameFile))
            {
                return true;
            }

            if (second.Identity.IsFolder && first.Folders.Any(second.Identity.IsSameFile))
            {
                return true;
            }

            return first.Identity.IsSameFile(second.Identity) &&
                   Path.GetFileName(first.Path) == Path.GetFileName(second.Path) &&
                   first.Folders.FirstOrDefault()?.IsSameFile(second.Folders.FirstOrDefault()) == true;
        }

        private static bool IsOverlapping(string first, string second)
        {
            first = first.Normalize();
            second = second.Normalize();

            return first == second ||
                   first.StartsWith(second + "/", StringComparison.Ordinal) ||
                   second.StartsWith(first + "/", StringComparison.Ordinal);
        }

        private static List<CleanupReasonDetail> Reasons(CleanupReason reason, string message)
        {
            return new List<CleanupReasonDetail> { new() { Reason = reason, Message = message } };
        }

        private string Localize(string key, Location location)
        {
            return _localizationService.GetLocalizedString(key, new Dictionary<string, object>
            {
                { "clientName", location.Item.ClientName },
                { "category", location.Item.Category ?? string.Empty },
                { "path", location.Path }
            });
        }

        private record Location(CleanupClientItem Item, string Path, FileIdentity Identity, List<FileIdentity> Folders);
    }
}
