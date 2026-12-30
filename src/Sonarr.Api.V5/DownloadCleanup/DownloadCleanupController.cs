using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.DownloadCleanup;
using Sonarr.Http;
using Sonarr.Http.REST;

namespace Sonarr.Api.V5.DownloadCleanup;

// Scanning and deleting are commands, see ScanDownloadsCommand and RemoveDownloadsCommand
[V5ApiController("downloadcleanup")]
public class DownloadCleanupController : Controller
{
    private readonly IDownloadCleanupService _downloadCleanupService;

    public DownloadCleanupController(IDownloadCleanupService downloadCleanupService)
    {
        _downloadCleanupService = downloadCleanupService;
    }

    [HttpGet]
    [Produces("application/json")]
    public Ok<DownloadCleanupResource> GetState()
    {
        return TypedResults.Ok(_downloadCleanupService.GetState().ToResource());
    }

    [HttpGet("defaults")]
    [Produces("application/json")]
    public Ok<CleanupDefaults> GetDefaults()
    {
        return TypedResults.Ok(_downloadCleanupService.GetDefaults());
    }

    [HttpPost("preview")]
    [Consumes("application/json")]
    [Produces("application/json")]
    public Results<Ok<DownloadCleanupPreviewResource>, BadRequest> GetPreview([FromBody] DownloadCleanupPreviewRequest request)
    {
        try
        {
            return TypedResults.Ok(_downloadCleanupService.GetPreview(request.ScanId, request.DownloadIds).ToResource());
        }
        catch (DownloadCleanupException ex)
        {
            throw new BadRequestException(ex.Message);
        }
    }
}
