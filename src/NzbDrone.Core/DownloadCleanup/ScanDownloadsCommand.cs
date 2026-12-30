using System.Collections.Generic;
using NzbDrone.Core.Messaging.Commands;

namespace NzbDrone.Core.DownloadCleanup
{
    // Only reads. Never scheduled, the user starts it from the page.
    public class ScanDownloadsCommand : Command
    {
        public string DownloadsFolder { get; set; } = string.Empty;
        public List<string> LibraryFolders { get; set; } = new();

        public override bool SendUpdatesToClient => true;
        public override bool UpdateScheduledTask => false;
        public override bool IsLongRunning => true;
    }
}
