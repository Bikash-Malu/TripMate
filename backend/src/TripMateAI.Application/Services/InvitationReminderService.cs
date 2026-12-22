using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Enums;

namespace TripMateAI.Application.Services;

public sealed class InvitationReminderService : IInvitationReminderService
{
    private readonly IAppDbContext _context;
    private readonly IEmailSender _email;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<InvitationReminderService> _logger;

    public InvitationReminderService(IAppDbContext context, IEmailSender email, IDateTimeProvider clock, ILogger<InvitationReminderService> logger)
    {
        _context = context;
        _email = email;
        _clock = clock;
        _logger = logger;
    }

    public async Task<int> SendRemindersAsync(string frontendBaseUrl, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var open = await _context.TripInvitations.AsNoTracking()
            .Where(i => i.Status == InvitationStatus.Pending && i.ExpiresAtUtc > now)
            .Select(i => new { i.Email, i.NormalizedEmail, i.TripId, i.InvitedById, i.ExpiresAtUtc })
            .ToListAsync(ct);
        if (open.Count == 0) return 0;

        var tripIds = open.Select(i => i.TripId).Distinct().ToList();
        var trips = await _context.Trips.AsNoTracking().Where(t => tripIds.Contains(t.Id)).Select(t => new { t.Id, t.Name, t.Destination }).ToDictionaryAsync(t => t.Id, ct);
        var inviterIds = open.Select(i => i.InvitedById).Distinct().ToList();
        var inviters = await _context.Users.AsNoTracking().Where(u => inviterIds.Contains(u.Id)).Select(u => new { u.Id, u.FirstName, u.LastName }).ToDictionaryAsync(u => u.Id, ct);
        var link = $"{frontendBaseUrl.TrimEnd('/')}/notifications";

        var sent = 0;
        foreach (var group in open.GroupBy(i => i.NormalizedEmail))
        {
            // The trip may have been deleted since the invitation was sent; those invitations are skipped.
            var lines = group.Where(i => trips.ContainsKey(i.TripId)).OrderBy(i => i.ExpiresAtUtc).Select(i =>
            {
                var t = trips[i.TripId];
                var who = inviters.TryGetValue(i.InvitedById, out var u) ? $"{u.FirstName} {u.LastName}".Trim() : "a TripMate member";
                var days = Math.Max(1, (int)Math.Ceiling((i.ExpiresAtUtc - now).TotalDays));
                return $"<li><strong>{WebUtility.HtmlEncode(t.Name)}</strong> ({WebUtility.HtmlEncode(t.Destination)}), invited by {WebUtility.HtmlEncode(who)}; " +
                       $"expires in {days} day{(days == 1 ? "" : "s")}</li>";
            }).ToList();
            if (lines.Count == 0) continue;

            var subject = lines.Count == 1 ? "Reminder: you have a trip invitation waiting" : $"Reminder: you have {lines.Count} trip invitations waiting";
            var body = $"<p>You have been invited to join {(lines.Count == 1 ? "a trip" : "trips")} on TripMate AI and have not answered yet:</p><ul>{string.Concat(lines)}</ul>" +
                       $"<p><a href=\"{link}\">Open your invitations</a> to accept or decline. Sign in with this email address.</p>";
            try
            {
                await _email.SendAsync(group.First().Email, subject, body, ct);
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One bad address must not stop the rest of the batch.
                _logger.LogWarning(ex, "Invitation reminder could not be sent to one recipient");
            }
        }

        _logger.LogInformation("Invitation reminders sent: {Sent} of {Recipients} recipients", sent, open.Select(i => i.NormalizedEmail).Distinct().Count());
        return sent;
    }
}
