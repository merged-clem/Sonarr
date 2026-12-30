using NzbDrone.Common.Extensions;
using NzbDrone.Core.History;
using NzbDrone.Core.MediaFiles.EpisodeImport.ImportStatus;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Tv;

namespace Sonarr.Api.V5.ImportStatus;

public class EpisodeLastHistoryResource
{
    public int EpisodeId { get; set; }
    public EpisodeHistoryEventType EventType { get; set; }
    public EpisodeDisplayStatus? DisplayStatus { get; set; }
    public DateTime Date { get; set; }
    public string? SourceTitle { get; set; }
    public string? DownloadClient { get; set; }
    public string? Message { get; set; }
    public string? Reason { get; set; }
}

public class UnimportedFileResource
{
    public required string RelativePath { get; set; }
    public List<int> EpisodeIds { get; set; } = [];
    public DateTime? Checked { get; set; }
    public List<string> Reasons { get; set; } = [];
}

public class SeriesFilesStatusResource
{
    public SeriesScanSkippedReason? ScanSkippedReason { get; set; }
    public string? RootFolderPath { get; set; }
    public List<UnimportedFileResource> UnimportedFiles { get; set; } = [];
}

public static class ImportStatusResourceMapper
{
    public static List<EpisodeLastHistoryResource> ToResource(this IEnumerable<EpisodeHistory> models)
    {
        return models.Select(model => new EpisodeLastHistoryResource
        {
            EpisodeId = model.EpisodeId,
            EventType = model.EventType,
            DisplayStatus = EpisodeStatusQuery.FromHistory(model.EventType),
            Date = model.Date,
            SourceTitle = model.SourceTitle,
            DownloadClient = GetData(model, "downloadClientName") ?? GetData(model, "downloadClient"),
            Message = GetData(model, "message"),
            Reason = GetData(model, "reason")
        }).ToList();
    }

    public static SeriesFilesStatusResource ToResource(this SeriesFilesStatus model)
    {
        return new SeriesFilesStatusResource
        {
            ScanSkippedReason = model.ScanSkippedReason,
            RootFolderPath = model.RootFolderPath,
            UnimportedFiles = model.UnimportedFiles.Select(f => new UnimportedFileResource
            {
                RelativePath = f.RelativePath,
                EpisodeIds = f.EpisodeIds,
                Checked = f.Checked,
                Reasons = f.Reasons
            }).ToList()
        };
    }

    private static string? GetData(EpisodeHistory model, string key)
    {
        var value = model.Data.GetValueOrDefault(key);

        return value.IsNullOrWhiteSpace() ? null : value;
    }
}
