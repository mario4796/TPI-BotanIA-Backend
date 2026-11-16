namespace BotanIA.Api.Hosting;

/// <summary>Keeps server endpoints out of the Angular navigation fallback.</summary>
public sealed class SpaRouteConstraint : IRouteConstraint
{
    private static readonly PathString[] ServerPaths = ["/api", "/hubs", "/health", "/swagger"];

    public bool Match(
        HttpContext? httpContext,
        IRouter? route,
        string routeKey,
        RouteValueDictionary values,
        RouteDirection routeDirection)
    {
        if (httpContext is null
            || (!HttpMethods.IsGet(httpContext.Request.Method) && !HttpMethods.IsHead(httpContext.Request.Method)))
        {
            return false;
        }

        return !ServerPaths.Any(prefix => httpContext.Request.Path.StartsWithSegments(
            prefix, StringComparison.OrdinalIgnoreCase));
    }
}
