using FluentValidation;
using TripMateAI.Application.Common;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.API.Middleware;

/// <summary>Maps exceptions to the standard error envelope. Never leaks stack traces.</summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = 499;
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted) throw;

            var (status, error) = Map(ex);
            if (status == 500) _logger.LogError(ex, "Unhandled exception for {Path}", context.Request.Path);
            else _logger.LogWarning("Request failed: {Code} {Message}", error.Code, error.Message);

            context.Response.Clear();
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(ApiResponse<object>.Fail(error));
        }
    }

    private static (int, ApiError) Map(Exception ex) => ex switch
    {
        ValidationException v => (400, new ApiError("validation_error", "One or more validation errors occurred.",
            v.Errors.GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))),
        NotFoundException n => (404, new ApiError("not_found", n.Message)),
        ForbiddenException f => (403, new ApiError("forbidden", f.Message)),
        UnauthorizedAccessException => (401, new ApiError("unauthorized", "Authentication is required.")),
        FeatureNotConfiguredException c => (503, new ApiError("not_configured", c.Message)),
        ExternalServiceException e => (502, new ApiError("upstream_error", e.Message)),
        DomainException d => (422, new ApiError("business_rule_violation", d.Message)),
        _ => (500, new ApiError("server_error", "An unexpected error occurred."))
    };
}
