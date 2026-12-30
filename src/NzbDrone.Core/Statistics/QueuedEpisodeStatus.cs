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

    private static EpisodeDownloadStatus? GetStatus(Queue.Queue item)
    {
        switch (item.TrackedDownloadState)
        {
            // No longer in progress, the library knows the status
            case TrackedDownloadState.Imported:
            case TrackedDownloadState.Ignored:
                return null;
            case TrackedDownloadState.Failed:
            case TrackedDownloadState.FailedPending:
                return EpisodeDownloadStatus.FailedOrWarning;
            case TrackedDownloadState.ImportBlocked:
                return EpisodeDownloadStatus.ImportBlocked;
        }

        if (item.Status == QueueStatus.Failed || item.TrackedDownloadStatus == TrackedDownloadStatus.Error)
        {
            return EpisodeDownloadStatus.FailedOrWarning;
        }

        // Before warnings, imports that are retried keep the warning from the last attempt
        if (item.TrackedDownloadState is TrackedDownloadState.ImportPending or TrackedDownloadState.Importing)
        {
            return EpisodeDownloadStatus.WaitingToImport;
        }

        if (item.Status == QueueStatus.Warning || item.TrackedDownloadStatus == TrackedDownloadStatus.Warning)
        {
            return EpisodeDownloadStatus.FailedOrWarning;
        }

        return item.Status switch
        {
            QueueStatus.Downloading => EpisodeDownloadStatus.Downloading,
            QueueStatus.Completed => EpisodeDownloadStatus.WaitingToImport,
            _ => EpisodeDownloadStatus.Queued
        };
    }
}
