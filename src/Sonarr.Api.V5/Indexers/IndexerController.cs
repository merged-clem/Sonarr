using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Validation;
using NzbDrone.SignalR;
using Sonarr.Api.V5.Provider;
using Sonarr.Http;

namespace Sonarr.Api.V5.Indexers;

[V5ApiController]
public class IndexerController : ProviderControllerBase<IndexerResource, IndexerBulkResource, IIndexer, IndexerDefinition>
{
    public static readonly IndexerResourceMapper ResourceMapper = new();
    public static readonly IndexerBulkResourceMapper BulkResourceMapper = new();

    private readonly IIndexerFactory _indexerFactory;
    private readonly IIndexerStatusService _indexerStatusService;
    private readonly ILocalizationService _localizationService;

    public IndexerController(IBroadcastSignalRMessage signalRBroadcaster,
        IndexerFactory indexerFactory,
        IIndexerStatusService indexerStatusService,
        ILocalizationService localizationService,
        DownloadClientExistsValidator downloadClientExistsValidator)
        : base(signalRBroadcaster, indexerFactory, "indexer", ResourceMapper, BulkResourceMapper)
    {
        _indexerFactory = indexerFactory;
        _indexerStatusService = indexerStatusService;
        _localizationService = localizationService;

        SharedValidator.RuleFor(c => c.Priority).InclusiveBetween(1, 50);
        SharedValidator.RuleFor(c => c.SeasonSearchMaximumSingleEpisodeAge).GreaterThanOrEqualTo(0);
        SharedValidator.RuleFor(c => c.DownloadClientId).SetValidator(downloadClientExistsValidator);
    }

    // One indexer of "testall", so that the UI can show each result as it arrives
    [HttpPost("{id:int}/test")]
    [Produces("application/json")]
    public Results<Ok<IndexerTestResource>, NotFound> TestSaved([FromRoute] int id)
    {
        var definition = _indexerFactory.Find(id);

        if (definition == null)
        {
            return TypedResults.NotFound();
        }

        var validation = definition.Settings.Validate();
        var failures = validation.Errors.Cast<FluentValidation.Results.ValidationFailure>().ToList();

        if (validation.IsValid)
        {
            failures = validation.Warnings.Cast<FluentValidation.Results.ValidationFailure>().ToList();
            failures.AddRange(_indexerFactory.Test(definition).Errors);
        }

        var noResultsMessage = _localizationService.GetLocalizedString("IndexerValidationNoResultsInConfiguredCategories");

        return TypedResults.Ok(IndexerTestResourceMapper.ToResource(id, failures, noResultsMessage));
    }

    [HttpGet("status")]
    [Produces("application/json")]
    public Ok<List<IndexerStatusResource>> GetStatus()
    {
        return TypedResults.Ok(_indexerStatusService.GetAll().Select(IndexerStatusResourceMapper.ToResource).ToList());
    }
}
