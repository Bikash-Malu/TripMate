using System.Text;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Application.Services;

/// <summary>
/// Answers questions about one trip. Only members may ask. The model is told the trip's destination, dates, budget and
/// plan, and nothing about the people on it. Conversations are not stored: the browser sends the last few turns each time.
/// </summary>
public sealed class AssistantService : IAssistantService
{
    private readonly IAppDbContext _context;
    private readonly ITripAssistant _assistant;
    private readonly IValidator<AssistantRequest> _validator;

    public AssistantService(IAppDbContext context, ITripAssistant assistant, IValidator<AssistantRequest> validator)
    {
        _context = context;
        _assistant = assistant;
        _validator = validator;
    }

    private const int MaxContextChars = 12_000;

    public async Task<AssistantReplyDto> AskAsync(Guid userId, Guid tripId, AssistantRequest request, CancellationToken ct)
    {
        await _validator.ValidateAndThrowAsync(request, ct);
        var (trip, _) = await TripAccess.LoadAsync(_context, userId, tripId, false, "", ct);
        var itinerary = await _context.Itineraries.AsNoTracking().Include(i => i.Days).ThenInclude(d => d.Items)
            .FirstOrDefaultAsync(i => i.TripId == tripId, ct);

        var sb = new StringBuilder();
        sb.AppendLine($"Trip: {trip.Name}");
        sb.AppendLine($"Destination: {trip.Destination}");
        sb.AppendLine($"Dates: {trip.StartDate:yyyy-MM-dd} to {trip.EndDate:yyyy-MM-dd}");
        sb.AppendLine($"Travelers: {trip.Members.Count}");
        sb.AppendLine($"Budget: {trip.TotalBudget:0.##} {trip.Currency}");
        if (itinerary is null) sb.AppendLine("Itinerary: none yet.");
        else
        {
            sb.AppendLine($"Itinerary summary: {itinerary.Summary}");
            foreach (var day in itinerary.Days.OrderBy(d => d.DayNumber))
            {
                sb.AppendLine($"Day {day.DayNumber} ({day.Date:yyyy-MM-dd}): {day.Title}");
                foreach (var i in day.Items.OrderBy(x => x.OrderIndex))
                    sb.AppendLine($"  - {(i.StartTime is { } t ? t.ToString("HH:mm") + " " : "")}{i.Name} [{i.Type}]{(i.EstimatedCost > 0 ? $" ~{i.EstimatedCost:0.##} {trip.Currency}" : "")}");
                if (sb.Length > MaxContextChars) { sb.AppendLine("(plan shortened)"); break; }
            }
        }
        var text = sb.Length > MaxContextChars ? sb.ToString(0, MaxContextChars) : sb.ToString();

        var reply = await _assistant.AskAsync(new AssistantTripContext(text), request.History ?? [], request.Message.Trim(), ct);
        return new AssistantReplyDto(reply);
    }
}
