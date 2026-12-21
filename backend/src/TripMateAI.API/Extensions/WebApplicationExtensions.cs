using TripMateAI.API.Middleware;

namespace TripMateAI.API.Extensions;

public static class WebApplicationExtensions
{
    /// <summary>
    /// The request pipeline, in the order that matters: headers and error handling outermost, authentication before the
    /// rate limiter (so per-user limits see the caller) and both before authorization. Shared with the end-to-end host
    /// so the browser tests run through exactly what production runs.
    /// </summary>
    public static WebApplication UseTripMatePipeline(this WebApplication app)
    {
        app.UseMiddleware<SecurityHeadersMiddleware>();
        if (app.Environment.IsProduction()) app.UseHsts(); // tells browsers to use HTTPS only; sent only on HTTPS responses
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseCors(ServiceCollectionExtensions.CorsPolicy);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapControllers();
        return app;
    }
}
