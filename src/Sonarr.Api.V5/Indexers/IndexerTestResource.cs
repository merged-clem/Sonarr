using FluentValidation.Results;
using NzbDrone.Common.Instrumentation;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Validation;

namespace Sonarr.Api.V5.Indexers;

public class IndexerTestResource
{
    public int Id { get; set; }
    public bool IsValid => Failures.All(f => f.IsWarning);
    public List<IndexerTestFailureResource> Failures { get; set; } = [];
}

public class IndexerTestFailureResource
{
    public string? Message { get; set; }
    public bool IsWarning { get; set; }
    public IndexerTestFailureKind Kind { get; set; }
}

public static class IndexerTestResourceMapper
{
    public static IndexerTestResource ToResource(int id, IEnumerable<ValidationFailure> failures, string noResultsMessage)
    {
        return new IndexerTestResource
        {
            Id = id,
            Failures = new NzbDroneValidationResult(failures).Failures.Select(f => new IndexerTestFailureResource
            {
                // Failure messages quote the request address, which carries the API key
                Message = CleanseLogMessage.Cleanse(f.ErrorMessage),
                IsWarning = f.IsWarning,
                Kind = IndexerTestFailureClassifier.Classify(f.PropertyName, f.ErrorMessage, noResultsMessage)
            }).ToList()
        };
    }
}
