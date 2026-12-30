using NzbDrone.Core.Statistics;

namespace Sonarr.Api.V5.Statistics;

public class DownloadStatusStatisticsResource
{
    public EpisodeDownloadStatus Status { get; set; }
    public int EpisodeCount { get; set; }
}

public static class DownloadStatusStatisticsResourceMapper
{
    public static DownloadStatusStatisticsResource MapToResource(this DownloadStatusStatistics model)
    {
        return new DownloadStatusStatisticsResource
        {
            Status = model.Status,
            EpisodeCount = model.EpisodeCount
        };
    }
}
