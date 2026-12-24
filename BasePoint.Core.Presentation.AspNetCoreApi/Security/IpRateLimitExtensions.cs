using BasePoint.Core.Shared;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

namespace BasePoint.Core.Presentation.AspNetCoreApi.Security
{
    public static class IpRateLimitExtensions
    {
        /// <summary>
        /// Policy with a limit of requests by IP in a fixed window, for [EnableRateLimiting(policyName)]. The
        /// application still has to call UseRateLimiter. Behind a proxy, configure the forwarded headers, or
        /// everyone shares the same limit.
        /// </summary>
        /// <param name="rejectionMessage">"code;text" answered with 429. One for all the policies.</param>
        public static IServiceCollection AddIpRateLimit(
            this IServiceCollection services,
            string policyName,
            int permitLimit,
            TimeSpan window,
            string rejectionMessage = null)
        {
            return services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                if (rejectionMessage is not null || options.OnRejected is null)
                {
                    var message = rejectionMessage ?? Constants.ErrorMessages.TooManyRequests;

                    // The same shape of the other errors.
                    options.OnRejected = async (context, cancellationToken) =>
                        await context.HttpContext.Response.WriteAsJsonAsync(
                            new[] { new ErrorMessage(message) }, cancellationToken);
                }

                options.AddPolicy(policyName, context => RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window }));
            });
        }
    }
}
