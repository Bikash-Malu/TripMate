using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Services;

/// <summary>
/// Runs one cheap query in the background at startup, so the first real request does not pay for opening the database
/// connection, building EF Core's model and compiling the trip-list query (several seconds on a cold start).
/// A failure is only logged: the API must start even if the database is not ready yet.
/// </summary>
public sealed class DatabaseWarmup : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<DatabaseWarmup> _logger;

    public DatabaseWarmup(IServiceScopeFactory scopes, ILogger<DatabaseWarmup> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            await db.Trips.AsNoTracking().Where(t => t.Members.Any()).Select(t => t.Id).Take(1).ToListAsync(stoppingToken);
            _logger.LogInformation("Database warm-up finished");
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Database warm-up skipped");
        }
    }
}
