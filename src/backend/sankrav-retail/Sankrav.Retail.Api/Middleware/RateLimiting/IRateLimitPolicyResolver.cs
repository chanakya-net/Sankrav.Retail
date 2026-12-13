using Microsoft.AspNetCore.Mvc.Filters;

namespace Sankrav.Retail.Api.Middleware.RateLimiting;

public interface IRateLimitPolicyResolver
{
    RateLimitPolicy Resolve(ActionExecutingContext context);
}
