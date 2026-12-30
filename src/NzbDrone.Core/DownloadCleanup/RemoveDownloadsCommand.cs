using System.Collections.Generic;
using NzbDrone.Core.Messaging.Commands;

namespace NzbDrone.Core.DownloadCleanup
{
    // Refers to a scan that is only kept in memory, so a command left over from before a restart does nothing
    public class RemoveDownloadsCommand : Command
    {
        public string ScanId { get; set; } = string.Empty;
        public List<string> DownloadIds { get; set; } = new();

        public override bool SendUpdatesToClient => true;
        public override bool UpdateScheduledTask => false;
        public override bool RequiresDiskAccess => true;
        public override bool IsLongRunning => true;
    }
}
