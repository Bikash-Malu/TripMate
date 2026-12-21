namespace TripMateAI.API.Middleware;

/// <summary>
/// Defensive headers for an API that only returns JSON or file downloads. Added when the response starts (not before),
/// so they survive the error handler clearing the response, and a controller that sets one itself (the document
/// download sets its own Content-Security-Policy) keeps its value.
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var response = (HttpResponse)state;
            var h = response.Headers;
            h.TryAdd("X-Content-Type-Options", "nosniff");
            h.TryAdd("X-Frame-Options", "DENY");
            h.TryAdd("Referrer-Policy", "no-referrer");
            h.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=(), payment=()");
            h.TryAdd("Cross-Origin-Resource-Policy", "same-site");
            // Swagger UI (development only) needs inline scripts, so it is the one path without a CSP.
            if (!response.HttpContext.Request.Path.StartsWithSegments("/swagger"))
                h.TryAdd("Content-Security-Policy", "default-src 'none'; frame-ancestors 'none'");
            // Responses hold personal and financial data: never keep them in shared or browser caches.
            if (response.HttpContext.Request.Path.StartsWithSegments("/api"))
                h.TryAdd("Cache-Control", "no-store");
            return Task.CompletedTask;
        }, context.Response);
        return _next(context);
    }
}
