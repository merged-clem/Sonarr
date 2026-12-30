using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Moq;
using NUnit.Framework;
using Sonarr.Http.Middleware;

namespace Sonarr.Http.Test.Middleware
{
    [TestFixture]
    public class CacheHeaderMiddlewareFixture
    {
        [TestCase(200, "max-age=31536000, public")]
        [TestCase(304, "max-age=31536000, public")]
        [TestCase(302, "no-cache, no-store")]
        [TestCase(404, "no-cache, no-store")]
        [TestCase(500, "no-cache, no-store")]
        public async Task should_only_let_the_browser_keep_successful_responses(int statusCode, string cacheControl)
        {
            var response = new StartingResponseFeature();
            var context = new DefaultHttpContext();
            context.Features.Set<IHttpResponseFeature>(response);

            var cacheable = new Mock<ICacheableSpecification>();
            cacheable.Setup(c => c.IsCacheable(It.IsAny<HttpRequest>())).Returns(true);

            var middleware = new CacheHeaderMiddleware(
                c =>
                {
                    c.Response.StatusCode = statusCode;
                    return Task.CompletedTask;
                },
                cacheable.Object);

            await middleware.InvokeAsync(context);
            await response.Start();

            context.Response.Headers.CacheControl.ToString().Should().Be(cacheControl);
        }

        private class StartingResponseFeature : HttpResponseFeature
        {
            private readonly List<(Func<object, Task>, object)> _onStarting = new();

            public override void OnStarting(Func<object, Task> callback, object state)
            {
                _onStarting.Add((callback, state));
            }

            public async Task Start()
            {
                foreach (var (callback, state) in _onStarting)
                {
                    await callback(state);
                }
            }
        }
    }
}
