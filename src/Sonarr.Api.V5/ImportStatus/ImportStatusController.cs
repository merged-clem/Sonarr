using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.MediaFiles.EpisodeImport.ImportStatus;
using Sonarr.Http;
using Sonarr.Http.REST;

namespace Sonarr.Api.V5.ImportStatus;

[V5ApiController]
public class ImportStatusController : Controller
{
    private readonly IImportStatusService _importStatusService;

    public ImportStatusController(IImportStatusService importStatusService)
    {
        _importStatusService = importStatusService;
    }

    [HttpGet("history")]
    [Produces("application/json")]
    public Results<Ok<List<EpisodeLastHistoryResource>>, BadRequest> GetLastHistory(int? seriesId, [FromQuery] List<int> episodeIds)
    {
        if (seriesId.HasValue)
        {
            return TypedResults.Ok(_importStatusService.GetLastHistoryBySeries(seriesId.Value).ToResource());
        }

        if (episodeIds.Any())
        {
            return TypedResults.Ok(_importStatusService.GetLastHistoryByEpisodes(episodeIds).ToResource());
        }

        throw new BadRequestException("seriesId or episodeIds must be provided");
    }

    [HttpGet("files")]
    [Produces("application/json")]
    public Ok<SeriesFilesStatusResource> GetFilesStatus([FromQuery] int seriesId)
    {
        return TypedResults.Ok(_importStatusService.GetFilesStatus(seriesId).ToResource());
    }
}
