using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Indexers;

namespace NzbDrone.Core.Test.IndexerTests
{
    [TestFixture]
    public class IndexerTestFailureClassifierFixture
    {
        private const string NoResults = "Query successful, but no results were returned";

        private static IndexerTestFailureKind Classify(string message, string propertyName = "")
        {
            return IndexerTestFailureClassifier.Classify(propertyName, message, NoResults);
        }

        [TestCase("HTTP request failed: [401:Unauthorized] [GET] at [http://indexer.local/api]", IndexerTestFailureKind.Unauthorized)]
        [TestCase("Unable to connect to indexer, invalid credentials. HTTP request failed: [403:Forbidden] [GET] at [http://indexer.local/api].", IndexerTestFailureKind.Forbidden)]
        [TestCase("HTTP request failed: [404:NotFound] [GET] at [http://indexer.local/api]", IndexerTestFailureKind.NotFound)]
        [TestCase("HTTP request failed: [429:TooManyRequests] [GET] at [http://indexer.local/api]", IndexerTestFailureKind.RateLimited)]
        [TestCase("HTTP request failed: [500:InternalServerError] [GET] at [http://indexer.local/api]", IndexerTestFailureKind.ServerError)]
        [TestCase("HTTP request failed: [523:523] [GET] at [http://indexer.local/api]", IndexerTestFailureKind.CloudflareOrigin)]
        [TestCase("HTTP request failed: [301:MovedPermanently] [GET] at [http://indexer.local/api]", IndexerTestFailureKind.Redirect)]
        [TestCase("Too many automatic redirections were attempted for http://a.local -> http://b.local", IndexerTestFailureKind.Redirect)]
        [TestCase("Indexer API call resulted in an unexpected StatusCode [Found]", IndexerTestFailureKind.Redirect)]
        [TestCase("Unable to connect to indexer, indexer's server is unavailable. Try again later. Http request timed out.", IndexerTestFailureKind.Timeout)]
        [TestCase("Unable to connect to indexer: Indexer responded with html content. Site is likely blocked or unavailable.", IndexerTestFailureKind.WebPage)]
        [TestCase("Unable to connect to indexer: Unable to access the site, blocked by CloudFlare Protection.", IndexerTestFailureKind.Cloudflare)]
        [TestCase("Unable to connect to indexer: Login failed", IndexerTestFailureKind.Login)]
        [TestCase("Unable to connect to indexer: Indexer responded with html content titled \"Sign in\"", IndexerTestFailureKind.Login)]
        [TestCase("Request limit reached: API limit reached", IndexerTestFailureKind.RateLimited)]
        [TestCase("Unable to connect to indexer connection failure. Connection refused (indexer.local:80).", IndexerTestFailureKind.Unreachable)]
        [TestCase("Unable to connect to indexer: Something else went wrong. Check the log surrounding this error for details", IndexerTestFailureKind.Unknown)]
        public void should_classify_by_what_the_message_says(string message, IndexerTestFailureKind expected)
        {
            Classify(message).Should().Be(expected);
        }

        [TestCase("HTTP request failed: [418:418] [GET] at [http://cloudflare.local/login/timeout?q=403]")]
        [TestCase("Unable to parse the feed from http://indexer.local/sign-in")]
        public void should_not_read_a_cause_from_the_address(string message)
        {
            Classify(message).Should().Be(IndexerTestFailureKind.Unknown);
        }

        [Test]
        public void should_only_report_a_cloudflare_check_when_sonarr_detected_one()
        {
            Classify("Site protected by CloudFlare CAPTCHA.", "CaptchaToken").Should().Be(IndexerTestFailureKind.CloudflareCheck);
            Classify("HTTP request failed: [403:Forbidden] [GET] at [http://indexer.local/api]").Should().Be(IndexerTestFailureKind.Forbidden);
        }

        [Test]
        public void should_classify_an_invalid_api_key_by_property()
        {
            Classify("Invalid API Key", "ApiKey").Should().Be(IndexerTestFailureKind.ApiKey);
        }

        [Test]
        public void should_classify_an_empty_feed()
        {
            Classify(NoResults).Should().Be(IndexerTestFailureKind.NoResults);
        }

        [TestCase(null)]
        [TestCase("")]
        public void should_not_guess_without_a_message(string message)
        {
            Classify(message).Should().Be(IndexerTestFailureKind.Unknown);
        }
    }
}
