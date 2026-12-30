using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.History;
using NzbDrone.Core.Queue;

namespace NzbDrone.Core.Tv
{
    /// <summary>
    /// The only definition of an episode's status in the Missing and Cutoff Unmet lists. The same expression is used to
    /// sort, to filter and to return the status that is shown, so those can't disagree.
    /// </summary>
    public class EpisodeStatusQuery
    {
        // What an episode without a file is shown as when this is the last thing that happened to it
        private static readonly Dictionary<EpisodeHistoryEventType, EpisodeDisplayStatus> HistoryStatuses = new()
        {
            [EpisodeHistoryEventType.Grabbed] = EpisodeDisplayStatus.NotImported,
            [EpisodeHistoryEventType.DownloadFailed] = EpisodeDisplayStatus.DownloadFailed
        };

        // Other events, such as a rename, say nothing about why there is no file
        public static readonly IReadOnlySet<EpisodeHistoryEventType> RelevantEventTypes = new HashSet<EpisodeHistoryEventType>
        {
            EpisodeHistoryEventType.Grabbed,
            EpisodeHistoryEventType.SeriesFolderImported,
            EpisodeHistoryEventType.DownloadFolderImported,
            EpisodeHistoryEventType.DownloadFailed,
            EpisodeHistoryEventType.DownloadIgnored,
            EpisodeHistoryEventType.EpisodeFileDeleted
        };

        private readonly ILookup<EpisodeDisplayStatus, int> _queuedEpisodeIds;
        private readonly List<EpisodeDisplayStatus> _filter;

        public EpisodeStatusQuery(IEnumerable<Queue.Queue> queue, List<EpisodeDisplayStatus> filter = null)
        {
            // An episode can be in the queue more than once, a problem is shown before anything else
            _queuedEpisodeIds = queue.Where(q => q.TrackedDownloadState != TrackedDownloadState.Imported)
                                     .SelectMany(q => q.Episodes.Select(e => new { e.Id, Item = q }))
                                     .GroupBy(e => e.Id, e => e.Item)
                                     .ToLookup(g => FromQueue(g.FirstOrDefault(IsProblem) ?? g.First()), g => g.Key);

            _filter = filter ?? [];
        }

        public static EpisodeDisplayStatus? FromHistory(EpisodeHistoryEventType eventType)
        {
            return HistoryStatuses.TryGetValue(eventType, out var status) ? status : null;
        }

        public static EpisodeDisplayStatus FromQueue(Queue.Queue item)
        {
            switch (item.Status)
            {
                case QueueStatus.Completed:
                    return item.TrackedDownloadState switch
                    {
                        TrackedDownloadState.ImportBlocked => EpisodeDisplayStatus.ImportBlocked,
                        TrackedDownloadState.FailedPending or TrackedDownloadState.Failed => EpisodeDisplayStatus.DownloadFailed,
                        TrackedDownloadState.Importing => EpisodeDisplayStatus.Importing,
                        _ when IsProblem(item) => EpisodeDisplayStatus.NotImported,
                        TrackedDownloadState.ImportPending => EpisodeDisplayStatus.WaitingToImport,
                        _ => EpisodeDisplayStatus.Downloaded
                    };
                case QueueStatus.Failed:
                    return EpisodeDisplayStatus.DownloadFailed;
                case QueueStatus.Warning:
                    return EpisodeDisplayStatus.DownloadProblem;
                case QueueStatus.Delay:
                case QueueStatus.Fallback:
                case QueueStatus.DownloadClientUnavailable:
                    return EpisodeDisplayStatus.Pending;
                case QueueStatus.Paused:
                    return EpisodeDisplayStatus.Paused;
                case QueueStatus.Queued:
                    return EpisodeDisplayStatus.Queued;
                case QueueStatus.Downloading:
                    return EpisodeDisplayStatus.Downloading;
                default:
                    return EpisodeDisplayStatus.Unknown;
            }
        }

        public string ToSql(bool hasFiles)
        {
            var queued = _queuedEpisodeIds.Select(g => $"WHEN \"Episodes\".\"Id\" IN ({string.Join(", ", g)}) THEN {(int)g.Key} ").Join("");
            var notQueued = hasFiles ? $"{(int)EpisodeDisplayStatus.EpisodeDownloaded}" : BuildMissingSql();

            return $"(CASE {queued}WHEN 1 = 1 THEN {notQueued} END)";
        }

        // Null when every status is wanted
        public string ToFilterSql(bool hasFiles)
        {
            return _filter.Empty() ? null : $"{ToSql(hasFiles)} IN ({string.Join(", ", _filter.Select(s => (int)s))})";
        }

        private static string BuildMissingSql()
        {
            var eventTypes = string.Join(", ", RelevantEventTypes.Select(e => (int)e));
            var statuses = HistoryStatuses.Select(s => $"WHEN {(int)s.Key} THEN {(int)s.Value}").Join(" ");

            return "COALESCE(CASE (SELECT \"History\".\"EventType\" FROM \"History\" " +
                   $"WHERE \"History\".\"EpisodeId\" = \"Episodes\".\"Id\" AND \"History\".\"EventType\" IN ({eventTypes}) " +
                   $"ORDER BY \"History\".\"Date\" DESC, \"History\".\"Id\" DESC LIMIT 1) {statuses} END, " +
                   $"CASE WHEN \"Episodes\".\"Monitored\" THEN {(int)EpisodeDisplayStatus.Missing} ELSE {(int)EpisodeDisplayStatus.Unmonitored} END)";
        }

        private static bool IsProblem(Queue.Queue item)
        {
            return item.TrackedDownloadStatus is TrackedDownloadStatus.Warning or TrackedDownloadStatus.Error ||
                   item.TrackedDownloadState is TrackedDownloadState.ImportBlocked or TrackedDownloadState.FailedPending or TrackedDownloadState.Failed ||
                   item.Status is QueueStatus.Failed or QueueStatus.Warning or QueueStatus.DownloadClientUnavailable;
        }
    }
}
