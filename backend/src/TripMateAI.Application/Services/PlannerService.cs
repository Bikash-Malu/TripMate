using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Application.Validators;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

public sealed class PlannerService : IPlannerService
{
    private readonly IAppDbContext _context;
    private readonly IItineraryGenerator _generator;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<GenerateItineraryRequest> _generateValidator;
    private readonly IValidator<ItineraryItemRequest> _itemValidator;
    private readonly IValidator<ReorderItineraryRequest> _reorderValidator;
    private readonly ILogger<PlannerService> _logger;

    public PlannerService(
        IAppDbContext context,
        IItineraryGenerator generator,
        IDateTimeProvider clock,
        IValidator<GenerateItineraryRequest> generateValidator,
        IValidator<ItineraryItemRequest> itemValidator,
        IValidator<ReorderItineraryRequest> reorderValidator,
        ILogger<PlannerService> logger)
    {
        _context = context;
        _generator = generator;
        _clock = clock;
        _generateValidator = generateValidator;
        _itemValidator = itemValidator;
        _reorderValidator = reorderValidator;
        _logger = logger;
    }

    private const int GenerationAttempts = 2;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public PlannerOptionsDto GetOptions() => new(
        PlannerCatalog.Interests, Enum.GetNames<TripPace>(), Enum.GetNames<AccommodationLevel>(),
        Enum.GetNames<GroupType>(), Enum.GetNames<ItineraryItemType>(), PlannerCatalog.MaxDays, PlannerCatalog.MaxTravelers);

    public async Task<ItineraryDto> GenerateAsync(Guid userId, GenerateItineraryRequest request, CancellationToken ct)
    {
        await _generateValidator.ValidateAndThrowAsync(request, ct);
        var prefs = new PlannerPreferences(
            request.Destination.Trim(), request.StartDate, request.EndDate, Math.Round(request.Budget, 2), request.Currency.ToUpperInvariant(),
            request.GroupType, request.Travelers,
            request.Interests.Select(i => PlannerCatalog.Interests.First(c => c.Equals(i, StringComparison.OrdinalIgnoreCase))).Distinct().ToList(),
            request.Pace, request.Accommodation, string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim());

        // Everything external happens before anything is saved, so a failure never leaves a half-built trip behind.
        var ai = await GenerateValidatedAsync(prefs, ct);
        var now = _clock.UtcNow;

        var trip = Trip.Create(userId, string.IsNullOrWhiteSpace(ai.TripTitle) ? $"Trip to {prefs.Destination}" : ai.TripTitle!,
            prefs.Destination, prefs.StartDate, prefs.EndDate, prefs.GroupType, prefs.Budget, prefs.Currency, ai.Summary);
        var itinerary = Itinerary.Create(trip.Id, ai.Summary, "gemini", JsonSerializer.Serialize(prefs, Json), now);
        BuildDays(itinerary, ai, prefs.StartDate);

        _context.Trips.Add(trip);
        _context.Itineraries.Add(itinerary);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Itinerary generated for trip {TripId}: {Days} days", trip.Id, itinerary.Days.Count);
        return ToDto(trip, itinerary, TripRole.TripManager);
    }

    public async Task<ItineraryDto> GetAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, itinerary, role) = await LoadAsync(userId, tripId, manager: false, ct);
        return ToDto(trip, itinerary, role);
    }

    public async Task<ItineraryDto> RegenerateAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, itinerary, role) = await LoadAsync(userId, tripId, manager: true, ct);
        PlannerPreferences stored;
        try { stored = JsonSerializer.Deserialize<PlannerPreferences>(itinerary.PreferencesJson, Json)!; }
        catch (JsonException) { throw new DomainException("This itinerary has no saved preferences and cannot be regenerated."); }

        // The trip is the source of truth for the fields it owns.
        var prefs = stored with
        {
            Destination = trip.Destination, StartDate = trip.StartDate, EndDate = trip.EndDate,
            Budget = trip.TotalBudget, Currency = trip.Currency, GroupType = trip.GroupType,
        };
        if (prefs.DayCount is < 1 or > PlannerCatalog.MaxDays)
            throw new DomainException($"AI planning supports trips of 1 to {PlannerCatalog.MaxDays} days.");

        var ai = await GenerateValidatedAsync(prefs, ct);
        itinerary.BeginRegeneration(ai.Summary, "gemini", JsonSerializer.Serialize(prefs, Json), _clock.UtcNow);
        BuildDays(itinerary, ai, prefs.StartDate);
        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Itinerary regenerated for trip {TripId}, version {Version}", tripId, itinerary.Version);
        return ToDto(trip, itinerary, role);
    }

    public async Task<ItineraryDto> AddItemAsync(Guid userId, Guid tripId, Guid dayId, ItineraryItemRequest request, CancellationToken ct)
    {
        await _itemValidator.ValidateAndThrowAsync(request, ct);
        var (trip, itinerary, role) = await LoadAsync(userId, tripId, manager: true, ct);
        itinerary.FindDay(dayId).AddItem(ToDetails(request));
        await _context.SaveChangesAsync(ct);
        return ToDto(trip, itinerary, role);
    }

    public async Task<ItineraryDto> UpdateItemAsync(Guid userId, Guid tripId, Guid itemId, ItineraryItemRequest request, CancellationToken ct)
    {
        await _itemValidator.ValidateAndThrowAsync(request, ct);
        var (trip, itinerary, role) = await LoadAsync(userId, tripId, manager: true, ct);
        itinerary.FindItem(itemId).Update(ToDetails(request));
        await _context.SaveChangesAsync(ct);
        return ToDto(trip, itinerary, role);
    }

    public async Task<ItineraryDto> DeleteItemAsync(Guid userId, Guid tripId, Guid itemId, CancellationToken ct)
    {
        var (trip, itinerary, role) = await LoadAsync(userId, tripId, manager: true, ct);
        itinerary.RemoveItem(itemId);
        await _context.SaveChangesAsync(ct);
        return ToDto(trip, itinerary, role);
    }

    public async Task<ItineraryDto> ReorderAsync(Guid userId, Guid tripId, ReorderItineraryRequest request, CancellationToken ct)
    {
        await _reorderValidator.ValidateAndThrowAsync(request, ct);
        var (trip, itinerary, role) = await LoadAsync(userId, tripId, manager: true, ct);
        itinerary.ApplyLayout(request.Days.Select(d => new DayLayout(d.DayId, d.ItemIds)).ToList());
        await _context.SaveChangesAsync(ct);
        return ToDto(trip, itinerary, role);
    }

    // ---- helpers ----

    /// <summary>Non-members get 404 (the trip's existence is not revealed); members who are not managers get 403 for edits.</summary>
    private async Task<(Trip Trip, Itinerary Itinerary, TripRole Role)> LoadAsync(Guid userId, Guid tripId, bool manager, CancellationToken ct)
    {
        var trip = await _context.Trips.Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.Id == tripId && t.Members.Any(m => m.UserId == userId), ct)
            ?? throw new NotFoundException("Trip", tripId);
        var role = trip.Members.First(m => m.UserId == userId).Role;
        if (manager && role != TripRole.TripManager)
            throw new ForbiddenException("Only a trip manager can change the itinerary.");
        var itinerary = await _context.Itineraries.Include(i => i.Days).ThenInclude(d => d.Items)
            .FirstOrDefaultAsync(i => i.TripId == tripId, ct)
            ?? throw new NotFoundException("Itinerary", tripId);
        return (trip, itinerary, role);
    }

    private async Task<AiItinerary> GenerateValidatedAsync(PlannerPreferences prefs, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= GenerationAttempts; attempt++)
        {
            var raw = await _generator.GenerateAsync(prefs, ct);
            try { return AiItineraryValidator.Sanitize(raw, prefs); }
            catch (AiItineraryValidator.InvalidAiOutputException ex)
            {
                _logger.LogWarning("AI itinerary rejected (attempt {Attempt}/{Max}): {Reason}", attempt, GenerationAttempts, ex.Message);
            }
        }
        throw new ExternalServiceException("The AI returned an incomplete itinerary. Please try again.");
    }

    private static void BuildDays(Itinerary itinerary, AiItinerary ai, DateOnly start)
    {
        // Dates come from the trip, never from the model.
        for (var i = 0; i < ai.Days.Count; i++)
        {
            var d = ai.Days[i];
            var day = itinerary.AddDay(i + 1, start.AddDays(i), d.Title, d.Notes);
            foreach (var it in d.Items)
                day.AddItem(new ItemDetails(it.Type, it.Name, it.Description, AiItineraryValidator.ParseTime(it.StartTime),
                    it.DurationMinutes, it.EstimatedCost, it.Address));
        }
    }

    private static ItemDetails ToDetails(ItineraryItemRequest r) => new(
        r.Type, r.Name, r.Description, AiItineraryValidator.ParseTime(r.StartTime), r.DurationMinutes, r.EstimatedCost, r.Address);

    private static ItineraryDto ToDto(Trip trip, Itinerary it, TripRole role)
    {
        var days = it.Days.OrderBy(d => d.DayNumber).Select(d =>
        {
            var items = d.Items.OrderBy(i => i.OrderIndex).Select(i => new ItineraryItemDto(
                i.Id, i.Type, i.Name, i.Description, i.StartTime?.ToString("HH:mm"), i.DurationMinutes, i.EstimatedCost,
                i.Address)).ToList();
            return new ItineraryDayDto(d.Id, d.DayNumber, d.Date, d.Title, d.Notes, items.Sum(x => x.EstimatedCost), items);
        }).ToList();
        var total = days.Sum(d => d.EstimatedCost);
        return new ItineraryDto(trip.Id, trip.Name, trip.Destination, trip.StartDate, trip.EndDate, trip.Currency,
            trip.TotalBudget, it.Summary, it.Source, it.Version, it.GeneratedAtUtc, total, total > trip.TotalBudget,
            role.ToString(), it.Days.Count != trip.DurationDays, days);
    }
}
