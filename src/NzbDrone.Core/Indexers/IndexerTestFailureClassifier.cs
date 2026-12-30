using System;
using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;

namespace NzbDrone.Core.Indexers
{
    // Each kind only says what the failure itself shows, the UI turns it into a hint
    public enum IndexerTestFailureKind
    {
        Unknown,
        Timeout,
        CloudflareCheck,
        Cloudflare,
        CloudflareOrigin,
        Unauthorized,
        Forbidden,
        NotFound,
        RateLimited,
        ServerError,
        Redirect,
        WebPage,
        Login,
        Unreachable,
        ApiKey,
        NoResults
    }

    public static class IndexerTestFailureClassifier
    {
        // Sonarr's own HTTP errors look like "HTTP request failed: [403:Forbidden] [GET] at [url]"
        private static readonly Regex StatusRegex = new(@"\[(?<status>[1-5]\d\d):\w+\]|\bHTTP(?: status(?: code)?)? (?<status>[1-5]\d\d)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex UrlRegex = new(@"https?://[^\s\]""']+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex UnexpectedRedirectRegex = new(@"unexpected StatusCode \[(Moved|MovedPermanently|Found|Redirect|SeeOther|TemporaryRedirect|PermanentRedirect)\]", RegexOptions.Compiled);
        private static readonly Regex RedirectRegex = new(@"too many automatic redirections", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex TimeoutRegex = new(@"timed out|timeout|a task was canceled", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex LoginRegex = new(@"\b(log[ -]?in|logged[ -]in|sign[ -]?in)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex UnreachableRegex = new(@"connection refused|connection reset|connection failure|no such host|name or service not known|nodename nor servname|name does not resolve|network is unreachable|no route to host|SSL connection could not be established|please check your DNS", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static IndexerTestFailureKind Classify(string propertyName, string message, string noResultsMessage)
        {
            if (propertyName == "CaptchaToken")
            {
                return IndexerTestFailureKind.CloudflareCheck;
            }

            if (propertyName == "ApiKey")
            {
                return IndexerTestFailureKind.ApiKey;
            }

            if (message.IsNullOrWhiteSpace())
            {
                return IndexerTestFailureKind.Unknown;
            }

            if (message == noResultsMessage)
            {
                return IndexerTestFailureKind.NoResults;
            }

            // Addresses are left out so that a host or path name is never read as a cause
            var text = UrlRegex.Replace(message, string.Empty);

            if (text.Contains("cloudflare", StringComparison.OrdinalIgnoreCase))
            {
                return IndexerTestFailureKind.Cloudflare;
            }

            var status = StatusRegex.Match(text);

            if (status.Success)
            {
                var kind = FromStatusCode(int.Parse(status.Groups["status"].Value));

                if (kind != IndexerTestFailureKind.Unknown)
                {
                    return kind;
                }
            }

            if (RedirectRegex.IsMatch(message) || UnexpectedRedirectRegex.IsMatch(text))
            {
                return IndexerTestFailureKind.Redirect;
            }

            if (TimeoutRegex.IsMatch(text))
            {
                return IndexerTestFailureKind.Timeout;
            }

            if (LoginRegex.IsMatch(text))
            {
                return IndexerTestFailureKind.Login;
            }

            // After the login check, as a page title can say that it wants a login
            if (text.Contains("html content", StringComparison.OrdinalIgnoreCase))
            {
                return IndexerTestFailureKind.WebPage;
            }

            if (text.Contains("request limit", StringComparison.OrdinalIgnoreCase))
            {
                return IndexerTestFailureKind.RateLimited;
            }

            if (UnreachableRegex.IsMatch(text))
            {
                return IndexerTestFailureKind.Unreachable;
            }

            return IndexerTestFailureKind.Unknown;
        }

        private static IndexerTestFailureKind FromStatusCode(int status)
        {
            return status switch
            {
                301 or 302 or 303 or 307 or 308 => IndexerTestFailureKind.Redirect,
                401 => IndexerTestFailureKind.Unauthorized,
                403 => IndexerTestFailureKind.Forbidden,
                404 => IndexerTestFailureKind.NotFound,
                429 => IndexerTestFailureKind.RateLimited,
                >= 520 and <= 527 => IndexerTestFailureKind.CloudflareOrigin,
                >= 500 => IndexerTestFailureKind.ServerError,
                _ => IndexerTestFailureKind.Unknown
            };
        }
    }
}
