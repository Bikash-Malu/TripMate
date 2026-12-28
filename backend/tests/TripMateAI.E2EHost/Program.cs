using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TripMateAI.API.Extensions;
using TripMateAI.Application;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Infrastructure.DependencyInjection;
using TripMateAI.Infrastructure.Persistence.Context;

// A real, listening copy of the API for the browser (Playwright) tests. It is the production pipeline with three
// substitutions so no test depends on the outside world: a throwaway SQLite database, fake Gemini/Google/email, and
// in-memory file storage. It is for testing only and must never be deployed.
var dbFile = Path.Combine(Path.GetTempPath(), "tripmate-e2e.db");
foreach (var f in new[] { dbFile, dbFile + "-wal", dbFile + "-shm" }) if (File.Exists(f)) File.Delete(f);

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("E2E_API_URL") ?? "http://localhost:5087");
foreach (var (k, v) in new Dictionary<string, string?>
{
    ["ConnectionStrings:DefaultConnection"] = "Server=.;Database=unused",
    ["Jwt:Issuer"] = "TripMateAI", ["Jwt:Audience"] = "TripMateAI.Client", ["Jwt:SigningKey"] = "e2e-signing-key-e2e-signing-key-0123456789",
    ["Jwt:AccessTokenMinutes"] = "15", ["Jwt:RefreshTokenDays"] = "14",
    ["Frontend:BaseUrl"] = "http://localhost:5173", ["Cors:AllowedOrigins:0"] = "http://localhost:5173",
    ["RateLimiting:AuthPermitPerMinute"] = "10000", ["RateLimiting:AiPermitPerMinute"] = "10000", ["RateLimiting:InvitePermitPerMinute"] = "10000",
}) builder.Configuration[k] = v;

builder.Services.AddApplication().AddInfrastructure(builder.Configuration).AddApiServices(builder.Configuration, builder.Environment);
builder.Services.AddControllers().AddApplicationPart(typeof(ServiceCollectionExtensions).Assembly); // the controllers live in the API assembly

builder.Services.RemoveAll<DbContextOptions<AppDbContext>>();
builder.Services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite($"DataSource={dbFile}"));
var mail = new Outbox();
builder.Services.AddSingleton(mail);
builder.Services.RemoveAll<IEmailSender>(); builder.Services.AddSingleton<IEmailSender>(mail);
builder.Services.RemoveAll<IItineraryGenerator>(); builder.Services.AddSingleton<IItineraryGenerator, FakeGenerator>();
builder.Services.RemoveAll<IFileStorage>(); builder.Services.AddSingleton<IFileStorage, MemoryStorage>();
builder.Services.RemoveAll<ITripAssistant>(); builder.Services.AddSingleton<ITripAssistant, FakeAssistant>();
builder.Services.RemoveAll<IPlaceLookup>(); builder.Services.AddSingleton<IPlaceLookup, FakePlaces>();

var app = builder.Build();
using (var scope = app.Services.CreateScope()) scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();

app.UseTripMatePipeline();
// Lets a test read the invitation and password-reset emails a real inbox would have received.
app.MapGet("/__e2e/emails", (string to) => mail.Sent.Where(m => m.To.Equals(to, StringComparison.OrdinalIgnoreCase)).Select(m => new { m.Subject, m.Body }));
app.Run();

public sealed class Outbox : IEmailSender
{
    public ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();
    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default) { Sent.Enqueue((toEmail, subject, htmlBody)); return Task.CompletedTask; }
}

public sealed class FakeGenerator : IItineraryGenerator
{
    public Task<AiItinerary> GenerateAsync(PlannerPreferences p, CancellationToken ct)
        => Task.FromResult(new AiItinerary($"Trip to {p.Destination}", "A relaxed plan for the group.", Enumerable.Range(1, p.DayCount).Select(d =>
            new AiDay($"Day {d}: exploring {p.Destination}", null,
            [
                new AiItem(ItineraryItemType.Attraction, $"Old Fort {d}", "A landmark", "09:00", 90, 200, null),
                new AiItem(ItineraryItemType.Food, $"Unknown Cafe {d}", "Lunch", "13:00", 60, 500, null),
            ])).ToList()));
}

public sealed class MemoryStorage : IFileStorage
{
    private readonly ConcurrentDictionary<string, byte[]> _files = new();
    public Task SaveAsync(string key, Stream content, CancellationToken ct) { using var ms = new MemoryStream(); content.CopyTo(ms); _files[key] = ms.ToArray(); return Task.CompletedTask; }
    public Task<Stream?> OpenAsync(string key, CancellationToken ct) => Task.FromResult<Stream?>(_files.TryGetValue(key, out var b) ? new MemoryStream(b) : null);
    public Task DeleteAsync(string key, CancellationToken ct) { _files.TryRemove(key, out _); return Task.CompletedTask; }
}

/// <summary>No place suggestions and no pictures, so the browser tests never call Photon or Wikipedia.</summary>
public sealed class FakePlaces : IPlaceLookup
{
    public Task<IReadOnlyList<PlaceSuggestionDto>> SearchAsync(string query, CancellationToken ct) => Task.FromResult<IReadOnlyList<PlaceSuggestionDto>>([]);
    public Task<PlaceImageDto?> FindImageAsync(string query, CancellationToken ct) => Task.FromResult<PlaceImageDto?>(null);
}

public sealed class FakeAssistant : ITripAssistant
{
    public Task<string> AskAsync(AssistantTripContext context, IReadOnlyList<AssistantTurnDto> history, string message, CancellationToken ct)
        => Task.FromResult($"Here is a tip about: {message}");
}
