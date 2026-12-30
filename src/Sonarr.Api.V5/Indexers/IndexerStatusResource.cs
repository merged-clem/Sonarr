using NzbDrone.Core.Indexers;

namespace Sonarr.Api.V5.Indexers;

public class IndexerStatusResource
{
    public int IndexerId { get; set; }
    public DateTime? InitialFailure { get; set; }
    public DateTime? MostRecentFailure { get; set; }
    public DateTime? DisabledTill { get; set; }
}

public static class IndexerStatusResourceMapper
{
    public static IndexerStatusResource ToResource(IndexerStatus status)
    {
        return new IndexerStatusResource
        {
            IndexerId = status.ProviderId,
            InitialFailure = status.InitialFailure,
            MostRecentFailure = status.MostRecentFailure,

            // A pause that has run out is not a pause
            DisabledTill = status.IsDisabled() ? status.DisabledTill : null
        };
    }
}
