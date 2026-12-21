using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Application.Services;

public sealed class Notifier : INotifier
{
    private readonly IAppDbContext _context;

    public Notifier(IAppDbContext context)
    {
        _context = context;
    }

    public async Task NotifyAsync(Guid actorId, IEnumerable<Guid> recipients, string type, string message, Guid? tripId, CancellationToken ct)
    {
        var targets = recipients.Where(r => r != actorId).Distinct().ToList();
        if (targets.Count == 0) return;
        var actor = await _context.Users.AsNoTracking().Where(u => u.Id == actorId).Select(u => new { u.FirstName, u.LastName }).FirstOrDefaultAsync(ct);
        var text = message.Replace("{actor}", actor is null ? "Someone" : $"{actor.FirstName} {actor.LastName}".Trim());
        foreach (var r in targets) _context.Notifications.Add(Notification.Create(r, type, text, tripId));
    }
}
