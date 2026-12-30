using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using FluentValidation.Results;
using NUnit.Framework;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Torznab;
using NzbDrone.Core.Validation;
using Sonarr.Api.V5.Indexers;

namespace NzbDrone.Api.Test.v5.Indexers
{
    [TestFixture]
    public class IndexerResourceFixture
    {
        private static IndexerDefinition GivenIndexer(params FailDownloads[] failDownloads)
        {
            return new IndexerDefinition
            {
                EnableRss = true,
                Priority = 25,
                Settings = new TorznabSettings { FailDownloads = failDownloads.Select(f => (int)f).ToList() }
            };
        }

        private static IEnumerable<int> FailDownloadsAfter(IndexerBulkResource resource)
        {
            var definitions = new List<IndexerDefinition> { GivenIndexer(FailDownloads.Executables) };

            new IndexerBulkResourceMapper().UpdateModel(resource, definitions);

            return ((TorznabSettings)definitions.Single().Settings).FailDownloads;
        }

        [Test]
        public void bulk_edit_should_keep_fail_downloads_when_not_sent()
        {
            FailDownloadsAfter(new IndexerBulkResource { Priority = 10 }).Should().Equal((int)FailDownloads.Executables);
        }

        [Test]
        public void bulk_edit_should_replace_fail_downloads()
        {
            var resource = new IndexerBulkResource { FailDownloads = [FailDownloads.PotentiallyDangerous, FailDownloads.UserDefinedExtensions, (FailDownloads)99] };

            FailDownloadsAfter(resource).Should().Equal((int)FailDownloads.PotentiallyDangerous, (int)FailDownloads.UserDefinedExtensions);
        }

        [Test]
        public void bulk_edit_should_clear_fail_downloads_with_an_empty_list()
        {
            FailDownloadsAfter(new IndexerBulkResource { FailDownloads = [] }).Should().BeEmpty();
        }

        [Test]
        public void test_result_should_not_contain_the_api_key()
        {
            var failure = new ValidationFailure(string.Empty, "HTTP request failed: [404:NotFound] [GET] at [http://prowlarr:9696/1/api?t=tvsearch&apikey=0123456789abcdef0123456789abcdef]");

            var resource = IndexerTestResourceMapper.ToResource(1, [failure], "No results");

            resource.IsValid.Should().BeFalse();
            resource.Failures.Single().Message.Should().NotContain("0123456789abcdef").And.Contain("[404:NotFound]");
            resource.Failures.Single().Kind.Should().Be(IndexerTestFailureKind.NotFound);
        }

        [Test]
        public void test_result_with_only_warnings_should_be_valid()
        {
            var warning = new NzbDroneValidationFailure("ApiPath", "Jackett all endpoint is not supported") { IsWarning = true };

            var resource = IndexerTestResourceMapper.ToResource(1, [warning], "No results");

            resource.IsValid.Should().BeTrue();
            resource.Failures.Single().IsWarning.Should().BeTrue();
        }

        [Test]
        public void status_should_not_report_a_pause_that_has_ended()
        {
            var failed = DateTime.UtcNow.AddHours(-2);

            var resource = IndexerStatusResourceMapper.ToResource(new IndexerStatus { ProviderId = 3, MostRecentFailure = failed, DisabledTill = failed.AddHours(1) });

            resource.IndexerId.Should().Be(3);
            resource.MostRecentFailure.Should().Be(failed);
            resource.DisabledTill.Should().BeNull();
        }

        [Test]
        public void status_should_report_a_pause_that_is_running()
        {
            var until = DateTime.UtcNow.AddHours(1);

            IndexerStatusResourceMapper.ToResource(new IndexerStatus { ProviderId = 3, DisabledTill = until }).DisabledTill.Should().Be(until);
        }
    }
}
