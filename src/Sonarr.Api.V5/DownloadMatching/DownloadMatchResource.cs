using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.DownloadMatching;

namespace Sonarr.Api.V5.DownloadMatching;

public class DownloadMatchStatusResource
{
    public bool IsScanning { get; set; }
    public CleanupProgress? Progress { get; set; }
    public DownloadsFolderStatus? Failure { get; set; }
    public DownloadMatchScanResource? Scan { get; set; }
}

public class DownloadMatchScanResource
{
    public DateTime ScannedAt { get; set; }
    public required string DownloadsFolder { get; set; }
    public List<string> Problems { get; set; } = [];
    public int EpisodeCount { get; set; }
    public int ReadyCount { get; set; }
    public int PossibleCount { get; set; }
}

public class EpisodeDownloadMatchResource
{
    public int EpisodeId { get; set; }
    public DownloadMatchState State { get; set; }
    public string? Message { get; set; }
    public List<DownloadMatchFileResource> Files { get; set; } = [];
}

public class DownloadMatchFileResource
{
    public required string Path { get; set; }
    public long Size { get; set; }
    public DownloadMatchConfidence Confidence { get; set; }
    public string? Evidence { get; set; }
    public List<string> Cautions { get; set; } = [];
    public List<string> Rejections { get; set; } = [];
    public string? LibraryPath { get; set; }
}

// Added to the files of a manual import that were found by checking the downloads folder
public class DownloadMatchImportResource
{
    public DownloadMatchConfidence Confidence { get; set; }
    public string? Evidence { get; set; }
    public List<string> Cautions { get; set; } = [];
    public bool IsPreselected { get; set; }
    public string? ClientName { get; set; }
    public bool IsSeeding { get; set; }
    public DownloadCopyMode CopyMode { get; set; }
}

public static class DownloadMatchResourceMapper
{
    public static DownloadMatchStatusResource ToResource(this DownloadMatchStatus model)
    {
        return new DownloadMatchStatusResource
        {
            IsScanning = model.IsScanning,
            Progress = model.Progress,
            Failure = model.Failure,
            Scan = model.Scan == null ? null : new DownloadMatchScanResource
            {
                ScannedAt = model.Scan.ScannedAt,
                DownloadsFolder = model.Scan.DownloadsFolder,
                Problems = model.Scan.Problems,
                EpisodeCount = model.Scan.Matches.Count,
                ReadyCount = model.Scan.Matches.Values.Count(m => m.State == DownloadMatchState.Ready),
                PossibleCount = model.Scan.Matches.Values.Count(m => m.State == DownloadMatchState.Possible)
            }
        };
    }

    public static List<EpisodeDownloadMatchResource> ToResource(this IEnumerable<EpisodeDownloadMatch> models)
    {
        return models.Select(model => new EpisodeDownloadMatchResource
        {
            EpisodeId = model.EpisodeId,
            State = model.State,
            Message = model.Message,
            Files = model.Files.ConvertAll(f => new DownloadMatchFileResource
            {
                Path = f.Path,
                Size = f.Size,
                Confidence = f.Confidence,
                Evidence = f.Evidence,
                Cautions = f.Cautions,
                Rejections = f.Rejections,
                LibraryPath = f.LibraryPath
            })
        }).ToList();
    }

    public static DownloadMatchImportResource ToImportResource(this DownloadMatchImportItem model)
    {
        return new DownloadMatchImportResource
        {
            Confidence = model.File.Confidence,
            Evidence = model.File.Evidence,
            Cautions = model.File.Cautions,
            IsPreselected = model.IsPreselected,
            ClientName = model.ClientName,
            IsSeeding = model.IsSeeding,
            CopyMode = model.CopyMode
        };
    }
}
