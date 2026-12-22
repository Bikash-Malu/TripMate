using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Infrastructure.Persistence.Context;

namespace TripMateAI.API.IntegrationTests;

public sealed class CapturingEmailSender : IEmailSender
{
    public ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();
    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        Sent.Enqueue((toEmail, subject, htmlBody));
        return Task.CompletedTask;
    }
}

/// <summary>Stands in for Gemini: deterministic itineraries, and the ability to fail on demand.</summary>
public sealed class FakeItineraryGenerator : IItineraryGenerator
{
    private int _calls;
    public int Calls => _calls;
    public Exception? FailWith { get; set; }
    public Func<PlannerPreferences, AiItinerary>? Override { get; set; }
    public PlannerPreferences? LastPreferences { get; private set; }

    public Task<AiItinerary> GenerateAsync(PlannerPreferences p, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        LastPreferences = p;
        if (FailWith is not null) throw FailWith;
        if (Override is not null) return Task.FromResult(Override(p));
        var days = Enumerable.Range(1, p.DayCount).Select(d => new AiDay($"Day {d} in {p.Destination}", null,
        [
            new AiItem(ItineraryItemType.Attraction, $"Hawa Mahal {_calls}-{d}", "Iconic palace", "09:00", 90, 200, null),
            new AiItem(ItineraryItemType.Food, $"Unknown Cafe {d}", "Lunch", "13:00", 60, 500, null),
            new AiItem(ItineraryItemType.Transport, "Taxi", null, "15:00", 30, 300, null),
        ])).ToList();
        return Task.FromResult(new AiItinerary($"Trip {_calls}", "A fine trip.", days));
    }
}

/// <summary>Keeps uploaded files in memory so tests touch no disk.</summary>
public sealed class InMemoryFileStorage : IFileStorage
{
    public ConcurrentDictionary<string, byte[]> Files { get; } = new();
    public Task SaveAsync(string key, Stream content, CancellationToken ct)
    {
        // Same rule as LocalFileStorage, so a bad key fails here too and not only on a real disk.
        if (!System.Text.RegularExpressions.Regex.IsMatch(key, @"^[0-9a-f]{32}(\.[a-z0-9]{1,5})?$")) throw new ArgumentException("Invalid storage key.", nameof(key));
        using var ms = new MemoryStream();
        content.CopyTo(ms);
        Files[key] = ms.ToArray();
        return Task.CompletedTask;
    }
    public Task<Stream?> OpenAsync(string key, CancellationToken ct)
        => Task.FromResult<Stream?>(Files.TryGetValue(key, out var b) ? new MemoryStream(b) : null);
    public Task DeleteAsync(string key, CancellationToken ct) { Files.TryRemove(key, out _); return Task.CompletedTask; }
}

/// <summary>Stands in for the Gemini assistant: records what it was sent, and can fail on demand.</summary>
public sealed class FakeTripAssistant : ITripAssistant
{
    private int _calls;
    public int Calls => _calls;
    public Exception? FailWith { get; set; }
    public string? LastContext { get; private set; }
    public IReadOnlyList<TripMateAI.Application.DTOs.AssistantTurnDto>? LastHistory { get; private set; }
    public string? LastMessage { get; private set; }

    public Task<string> AskAsync(AssistantTripContext context, IReadOnlyList<TripMateAI.Application.DTOs.AssistantTurnDto> history, string message, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        LastContext = context.Text; LastHistory = history; LastMessage = message;
        if (FailWith is not null) throw FailWith;
        return Task.FromResult($"Answer to: {message}");
    }
}

/// <summary>Boots the real API against an in-memory SQLite database; emails are captured, not sent.</summary>
public class TestFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public CapturingEmailSender Emails { get; } = new();
    public FakeItineraryGenerator Generator { get; } = new();
    public InMemoryFileStorage Storage { get; } = new();
    public FakeTripAssistant Assistant { get; } = new();
    public FakePlaceLookup Places { get; } = new();
    public int AuthPermitPerMinute { get; init; } = 1000;
    public int AiPermitPerMinute { get; init; } = 1000;
    public int InvitePermitPerMinute { get; init; } = 1000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=.;Database=unused");
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-test-signing-key-0123456789");
        builder.UseSetting("RateLimiting:AuthPermitPerMinute", AuthPermitPerMinute.ToString());
        builder.UseSetting("RateLimiting:AiPermitPerMinute", AiPermitPerMinute.ToString());
        builder.UseSetting("RateLimiting:InvitePermitPerMinute", InvitePermitPerMinute.ToString());

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            _connection.Open();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(_connection));
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IItineraryGenerator>();
            services.AddSingleton<IItineraryGenerator>(Generator);
            services.RemoveAll<IFileStorage>();
            services.AddSingleton<IFileStorage>(Storage);
            services.RemoveAll<ITripAssistant>();
            services.AddSingleton<ITripAssistant>(Assistant);
            services.RemoveAll<IPlaceLookup>();
            services.AddSingleton<IPlaceLookup>(Places);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}




/// <summary>Stands in for the public place sources so tests never touch the network.</summary>
public sealed class FakePlaceLookup : IPlaceLookup
{
    public ConcurrentQueue<string> Queries { get; } = new();

    public Task<IReadOnlyList<TripMateAI.Application.DTOs.PlaceSuggestionDto>> SearchAsync(string query, CancellationToken ct)
    {
        Queries.Enqueue(query);
        return Task.FromResult<IReadOnlyList<TripMateAI.Application.DTOs.PlaceSuggestionDto>>(
            [new("Jaipur", "Jaipur, Rajasthan, India", "India", 26.91, 75.78)]);
    }

    public Task<TripMateAI.Application.DTOs.PlaceImageDto?> FindImageAsync(string query, CancellationToken ct)
        => Task.FromResult<TripMateAI.Application.DTOs.PlaceImageDto?>(query.Contains("nothing", StringComparison.OrdinalIgnoreCase)
            ? null : new("https://upload.wikimedia.org/x.jpg", query, "https://en.wikipedia.org/wiki/X"));
}
