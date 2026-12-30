using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Sonarr.Http.Extensions;

namespace Sonarr.Http.Middleware
{
    public class CacheHeaderMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ICacheableSpecification _cacheableSpecification;

        public CacheHeaderMiddleware(RequestDelegate next, ICacheableSpecification cacheableSpecification)
        {
            _next = next;
            _cacheableSpecification = cacheableSpecification;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (context.Request.Method != "OPTIONS")
            {
                if (_cacheableSpecification.IsCacheable(context.Request))
                {
                    context.Response.Headers.EnableCache();

                    // The status is only known once the response is about to be sent. Without this a
                    // browser keeps a "not found" for a year, e.g. a cover that isn't downloaded yet.
                    context.Response.OnStarting(() =>
                    {
                        var status = context.Response.StatusCode;

                        if (status >= 300 && status != StatusCodes.Status304NotModified)
                        {
                            context.Response.Headers.DisableCache();
                        }

                        return Task.CompletedTask;
                    });
                }
                else
                {
                    context.Response.Headers.DisableCache();
                }
            }

            await _next(context);
        }
    }
}
