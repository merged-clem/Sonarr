using NzbDrone.Core.DownloadCleanup;

namespace Sonarr.Api.V5.DownloadCleanup;

public class DownloadCleanupPreviewRequest
{
    public required string ScanId { get; set; }
    public required List<string> DownloadIds { get; set; }
}

public class DownloadCleanupResource
{
    public bool IsScanning { get; set; }
    public bool IsRemoving { get; set; }
    public string? Error { get; set; }
    public CleanupProgress? Progress { get; set; }
    public DownloadCleanupScanResource? Scan { get; set; }
    public List<CleanupRemovalResult>? LastRemoval { get; set; }
}

public class DownloadCleanupScanResource
{
    public required string Id { get; set; }
    public DateTime ScannedAt { get; set; }
    public required string DownloadsFolder { get; set; }
    public required List<string> LibraryFolders { get; set; }
    public bool IsComplete { get; set; }
    public required List<string> Problems { get; set; }
    public required List<DownloadCleanupDownloadResource> Downloads { get; set; }
}

public class DownloadCleanupDownloadResource
{
    public required string Id { get; set; }
    public required string Path { get; set; }
    public CleanupStatus Status { get; set; }
    public long Size { get; set; }
    public long BytesFreed { get; set; }
    public bool CanRemove { get; set; }
    public required List<CleanupReasonDetail> Reasons { get; set; }
    public required List<DownloadCleanupFileResource> Files { get; set; }
    public string? ClientName { get; set; }
    public bool IsSeeding { get; set; }
    public double? Ratio { get; set; }
}

public class DownloadCleanupFileResource
{
    public required string RelativePath { get; set; }
    public long Size { get; set; }
    public CleanupFileStatus Status { get; set; }
    public string? LibraryPath { get; set; }
}

public class DownloadCleanupPreviewResource
{
    public required List<DownloadCleanupDownloadResource> Downloads { get; set; }
    public required List<DownloadCleanupDownloadResource> Refused { get; set; }
    public long BytesFreed { get; set; }
}

public static class DownloadCleanupResourceMapper
{
    public static DownloadCleanupResource ToResource(this CleanupState model)
    {
        return new DownloadCleanupResource
        {
            IsScanning = model.IsScanning,
            IsRemoving = model.IsRemoving,
            Error = model.Error,
            Progress = model.Progress,
            LastRemoval = model.LastRemoval,
            Scan = model.Scan == null ? null : new DownloadCleanupScanResource
            {
                Id = model.Scan.Id,
                ScannedAt = model.Scan.ScannedAt,
                DownloadsFolder = model.Scan.DownloadsFolder,
                LibraryFolders = model.Scan.LibraryFolders,
                IsComplete = model.Scan.IsComplete,
                Problems = model.Scan.Problems,
                Downloads = model.Scan.Downloads.ConvertAll(ToResource)
            }
        };
    }

    public static DownloadCleanupPreviewResource ToResource(this CleanupPreview model)
    {
        return new DownloadCleanupPreviewResource
        {
            Downloads = model.Downloads.ConvertAll(ToResource),
            Refused = model.Refused.ConvertAll(ToResource),
            BytesFreed = model.BytesFreed
        };
    }

    private static DownloadCleanupDownloadResource ToResource(CleanupDownload model)
    {
        return new DownloadCleanupDownloadResource
        {
            Id = model.Id,
            Path = model.Path,
            Status = model.Status,
            Size = model.Size,
            BytesFreed = model.BytesFreed,
            CanRemove = model.CanRemove,
            Reasons = model.Reasons,
            Files = model.Files.ConvertAll(f => new DownloadCleanupFileResource
            {
                RelativePath = f.RelativePath,
                Size = f.Size,
                Status = f.Status,
                LibraryPath = f.LibraryPath
            }),
            ClientName = model.ClientItem?.ClientName,
            IsSeeding = model.ClientItem?.IsSeeding ?? false,
            Ratio = model.ClientItem?.Ratio
        };
    }
}
