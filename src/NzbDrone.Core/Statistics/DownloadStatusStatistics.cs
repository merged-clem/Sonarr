namespace NzbDrone.Core.Statistics;

public class DownloadStatusStatistics
{
    public EpisodeDownloadStatus Status { get; set; }
    public int EpisodeCount { get; set; }
}

// Every episode has exactly one of these, in display order
public enum EpisodeDownloadStatus
{
    Downloaded,
    DownloadedBelowCutoff,
    Downloading,
    Queued,
    WaitingToImport,
    ImportBlocked,
    FailedOrWarning,
    Missing,
    Unmonitored,
    NotAired
}
