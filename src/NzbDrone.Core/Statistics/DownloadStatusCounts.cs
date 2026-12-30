namespace NzbDrone.Core.Statistics;

public class DownloadStatusCounts
{
    public EpisodeDownloadStatus DownloadStatus { get; set; }
    public int QualityProfileId { get; set; }
    public int? QualityId { get; set; }
    public int EpisodeCount { get; set; }
}
