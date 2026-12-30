using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Download.Pending;
using NzbDrone.Core.DownloadMatching;
using NzbDrone.Core.Queue;
using NzbDrone.Core.Tv;
using NzbDrone.SignalR;
using Sonarr.Api.V5.Episodes;
using Sonarr.Http;
using Sonarr.Http.Extensions;

namespace Sonarr.Api.V5.Wanted;

[V5ApiController("wanted/cutoff")]
public class CutoffController : EpisodeControllerWithSignalR
{
    private readonly IEpisodeCutoffService _episodeCutoffService;
    private readonly IQueueService _queueService;
    private readonly IPendingReleaseService _pendingReleaseService;
    private readonly IDownloadMatchService _downloadMatchService;

    public CutoffController(IEpisodeCutoffService episodeCutoffService,
                        IEpisodeService episodeService,
                        ISeriesService seriesService,
                        IUpgradableSpecification upgradableSpecification,
                        ICustomFormatCalculationService formatCalculator,
                        IQueueService queueService,
                        IPendingReleaseService pendingReleaseService,
                        IDownloadMatchService downloadMatchService,
                        IBroadcastSignalRMessage signalRBroadcaster)
        : base(episodeService, seriesService, upgradableSpecification, formatCalculator, signalRBroadcaster)
    {
        _episodeCutoffService = episodeCutoffService;
        _queueService = queueService;
        _pendingReleaseService = pendingReleaseService;
        _downloadMatchService = downloadMatchService;
    }

    [HttpGet]
    [Produces("application/json")]
    public Ok<PagingResource<EpisodeResource>> GetCutoffUnmetEpisodes(
        [FromQuery] PagingRequestResource paging,
        [FromQuery] WantedEpisodeFilter filter,
        [FromQuery] bool monitored = true,
        [FromQuery] List<int>? seriesIds = null,
        [FromQuery] List<int>? qualityProfileIds = null,
        [FromQuery] List<SeriesTypes>? seriesType = null,
        [FromQuery] HashSet<int>? seriesTags = null,
        [FromQuery] List<int>? quality = null,
        [FromQuery] CutoffSubresource[]? includeSubresources = null)
    {
        var pagingResource = new PagingResource<EpisodeResource>(paging);
        var pagingSpec = pagingResource.MapToPagingSpec<EpisodeResource, Episode>(
            new HashSet<string>(EpisodeFileSortKeys.Names, StringComparer.OrdinalIgnoreCase)
            {
                "episodes.airDateUtc",
                "episodes.episodeNumber",
                "episodes.lastSearchTime",
                "episodes.seasonNumber",
                "episodes.title",
                "series.sortTitle",
                "status",
                "quality"
            },
            "episodes.airDateUtc",
            SortDirection.Ascending);

        var queue = _queueService.GetQueue().Concat(_pendingReleaseService.GetPendingQueue()).ToList();
        var queuedEpisodeIds = queue
            .SelectMany(q => q.Episodes.Select(e => e.Id))
            .Distinct()
            .ToList();

        var statusQuery = new EpisodeStatusQuery(queue, filter.Statuses);

        filter.Apply(pagingSpec, monitored, queuedEpisodeIds, _downloadMatchService.GetEpisodeIds(filter.DownloadMatches));

        if (seriesIds?.Any() == true)
        {
            pagingSpec.FilterExpressions.Add(e => seriesIds.Contains(e.SeriesId));
        }

        if (qualityProfileIds?.Any() == true)
        {
            pagingSpec.FilterExpressions.Add(e => qualityProfileIds.Contains(e.Series.QualityProfileId));
        }

        if (seriesType?.Any() == true)
        {
            pagingSpec.FilterExpressions.Add(e => seriesType.Contains(e.Series.SeriesType));
        }

        var includeSeries = includeSubresources.Contains(CutoffSubresource.Series);
        var includeEpisodeFile = includeSubresources.Contains(CutoffSubresource.EpisodeFile);
        var includeImages = includeSubresources.Contains(CutoffSubresource.Images);

        var resource = pagingSpec.ApplyToPage(spec => _episodeCutoffService.EpisodesWhereCutoffUnmet(spec, seriesTags, quality, statusQuery, filter.HasSpecials()), v => MapToResource(v, includeSeries, includeEpisodeFile, includeImages));

        return TypedResults.Ok(resource);
    }
}
