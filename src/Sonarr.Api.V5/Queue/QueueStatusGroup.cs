using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Queue;

namespace Sonarr.Api.V5.Queue
{
    // Every queue item is in exactly one group, so the group counts always add up to the total.
    public enum QueueStatusGroup
    {
        Pending,
        Queued,
        Downloading,
        Paused,
        WaitingToImport,
        ImportBlocked,
        Failed
    }

    public static class QueueStatusGroupExtensions
    {
        public static QueueStatusGroup GetStatusGroup(this NzbDrone.Core.Queue.Queue item)
        {
            // Releases held by Sonarr that haven't been sent to a download client
            if (item.Status is QueueStatus.Delay or QueueStatus.DownloadClientUnavailable or QueueStatus.Fallback)
            {
                return QueueStatusGroup.Pending;
            }

            if (item.Status is QueueStatus.Failed or QueueStatus.Warning ||
                item.TrackedDownloadState is TrackedDownloadState.FailedPending or TrackedDownloadState.Failed ||
                item.TrackedDownloadStatus == TrackedDownloadStatus.Error)
            {
                return QueueStatusGroup.Failed;
            }

            if (item.Status == QueueStatus.Completed)
            {
                if (item.TrackedDownloadState == TrackedDownloadState.Importing)
                {
                    return QueueStatusGroup.WaitingToImport;
                }

                // Some problems (no eligible files, invalid path) add a warning without changing the state to ImportBlocked
                return item.TrackedDownloadState == TrackedDownloadState.ImportBlocked || item.TrackedDownloadStatus == TrackedDownloadStatus.Warning
                    ? QueueStatusGroup.ImportBlocked
                    : QueueStatusGroup.WaitingToImport;
            }

            return item.Status switch
            {
                QueueStatus.Queued => QueueStatusGroup.Queued,
                QueueStatus.Paused => QueueStatusGroup.Paused,
                _ => QueueStatusGroup.Downloading
            };
        }
    }
}
