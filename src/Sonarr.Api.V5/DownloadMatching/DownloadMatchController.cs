using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.DownloadMatching;
using Sonarr.Http;
using Sonarr.Http.REST;

namespace Sonarr.Api.V5.DownloadMatching;

// Checking is a command, see FindDownloadedEpisodesCommand. Importing is a manual import.
[V5ApiController("downloadmatch")]
public class DownloadMatchController : Controller
{
    private readonly IDownloadMatchService _downloadMatchService;
    private readonly IDownloadsFolderService _downloadsFolderService;

    public DownloadMatchController(IDownloadMatchService downloadMatchService, IDownloadsFolderService downloadsFolderService)
    {
        _downloadMatchService = downloadMatchService;
        _downloadsFolderService = downloadsFolderService;
    }

    [HttpGet]
    [Produces("application/json")]
    public Ok<DownloadMatchStatusResource> GetStatus()
    {
        return TypedResults.Ok(_downloadMatchService.GetStatus().ToResource());
    }

    [HttpGet("folder")]
    [Produces("application/json")]
    public Ok<DownloadsFolderStatus> GetFolder(string? downloadsFolder)
    {
        return TypedResults.Ok(_downloadsFolderService.GetStatus(downloadsFolder));
    }

    // Episodes that weren't part of the last check are left out
    [HttpGet("episodes")]
    [Produces("application/json")]
    public Results<Ok<List<EpisodeDownloadMatchResource>>, BadRequest> GetEpisodes(int? seriesId, [FromQuery] List<int> episodeIds)
    {
        if (seriesId.HasValue)
        {
            return TypedResults.Ok(_downloadMatchService.GetBySeries(seriesId.Value).ToResource());
        }

        if (episodeIds.Any())
        {
            return TypedResults.Ok(_downloadMatchService.GetByEpisodes(episodeIds).ToResource());
        }

        throw new BadRequestException("seriesId or episodeIds must be provided");
    }
}
