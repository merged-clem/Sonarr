namespace Sonarr.Api.V5.Queue
{
    public class QueueStatusGroupResource
    {
        public QueueStatusGroup Group { get; set; }
        public int TotalCount { get; set; }
        public int Count { get; set; }
    }
}
