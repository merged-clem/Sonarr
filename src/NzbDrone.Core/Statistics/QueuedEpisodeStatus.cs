using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Queue;

namespace NzbDrone.Core.Statistics;

public static class QueuedEpisodeStatus
{
    // An episode can be in the queue more than once, the first of these that applies wins
    private static readonly List<EpisodeDownloadStatus> Precedence =
    [
        EpisodeDownloadStatus.FailedOrWarning,
        EpisodeDownloadStatus.ImportBlocked,
        EpisodeDownloadStatus.WaitingToImport,
        EpisodeDownloadStatus.Downloading,
        EpisodeDownloadStatus.Queued
    ];

    public static Dictionary<int, EpisodeDownloadStatus> ByEpisodeId(IEnumerable<Queue.Queue> queue)
    {
        return queue.Select(item => new { item.Episodes, Status = GetStatus(item) })
                    .Where(item => item.Status.HasValue && item.Episodes != null)
                    .SelectMany(item => item.Episodes.Select(episode => new { episode.Id, Status = item.Status.Value }))
                    .GroupBy(episode => episode.Id)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Status).MinBy(Precedence.IndexOf));
    }

    // Keep in line with the queue status pages (QueueStatusGroup), so the counts agree with what they list
    private static EpisodeDownloadStatus? GetStatus(Queue.Queue item)
    {
        // No longer in progress, the library knows the status
        if (item.TrackedDownloadState is TrackedDownloadState.Imported or TrackedDownloadState.Ignored)
        {
            return null;
        }

        if (item.Status is QueueStatus.Delay or QueueStatus.DownloadClientUnavailable or QueueStatus.Fallback)
        {
            return EpisodeDownloadStatus.Queued;
        }

        if (item.Status is QueueStatus.Failed or QueueStatus.Warning ||
            item.TrackedDownloadState is TrackedDownloadState.FailedPending or TrackedDownloadState.Failed ||
            item.TrackedDownloadStatus == TrackedDownloadStatus.Error)
        {
            return EpisodeDownloadStatus.FailedOrWarning;
        }

        if (item.Status == QueueStatus.Completed)
        {
            if (item.TrackedDownloadState == TrackedDownloadState.Importing)
            {
                return EpisodeDownloadStatus.WaitingToImport;
            }

            // Blocked imports go back to pending on every retry, the warning is what stays
            return item.TrackedDownloadState == TrackedDownloadState.ImportBlocked || item.TrackedDownloadStatus == TrackedDownloadStatus.Warning
                ? EpisodeDownloadStatus.ImportBlocked
                : EpisodeDownloadStatus.WaitingToImport;
        }

        return item.Status is QueueStatus.Queued or QueueStatus.Paused
            ? EpisodeDownloadStatus.Queued
            : EpisodeDownloadStatus.Downloading;
    }
}
