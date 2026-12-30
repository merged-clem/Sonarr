using NzbDrone.Core.Messaging.Commands;

namespace NzbDrone.Core.DownloadMatching
{
    // Only reads. Never scheduled and never imports anything, the user starts it and reviews the result.
    public class FindDownloadedEpisodesCommand : Command
    {
        // The folder the download client reports when empty
        public string DownloadsFolder { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool UpdateScheduledTask => false;
        public override bool IsLongRunning => true;
    }
}
