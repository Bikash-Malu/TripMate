using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

public sealed class NotificationService : INotificationService
{
    private readonly IAppDbContext _context;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<NotificationListQuery> _validator;

    public NotificationService(IAppDbContext context, IDateTimeProvider clock, IValidator<NotificationListQuery> validator)
    {
        _context = context;
        _clock = clock;
        _validator = validator;
    }

    public async Task<NotificationListDto> ListAsync(Guid userId, NotificationListQuery query, CancellationToken ct)
    {
        await _validator.ValidateAndThrowAsync(query, ct);
        var q = _context.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (query.UnreadOnly) q = q.Where(n => n.ReadAtUtc == null);

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(n => n.CreatedAt).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);

        // Only link to trips that still exist and that the user still belongs to.
        var ids = rows.Where(n => n.TripId is not null).Select(n => n.TripId!.Value).Distinct().ToList();
        var trips = (await _context.Trips.AsNoTracking().Where(t => ids.Contains(t.Id) && t.Members.Any(m => m.UserId == userId))
            .Select(t => new { t.Id, t.Name }).ToListAsync(ct)).ToDictionary(t => t.Id, t => t.Name);
        var items = rows.Select(n => new NotificationDto(n.Id, n.Type, n.Message,
            n.TripId is { } t && trips.ContainsKey(t) ? t : null, n.TripId is { } t2 ? trips.GetValueOrDefault(t2) : null, n.CreatedAt, n.IsRead)).ToList();
        return new NotificationListDto(items, query.Page, query.PageSize, total, await UnreadCountAsync(userId, ct));
    }

    public Task<int> UnreadCountAsync(Guid userId, CancellationToken ct)
        => _context.Notifications.CountAsync(n => n.UserId == userId && n.ReadAtUtc == null, ct);

    public async Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct)
    {
        var n = await Find(userId, notificationId, ct);
        n.MarkRead(_clock.UtcNow);
        await _context.SaveChangesAsync(ct);
    }

    public async Task MarkAllReadAsync(Guid userId, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        foreach (var n in await _context.Notifications.Where(n => n.UserId == userId && n.ReadAtUtc == null).ToListAsync(ct)) n.MarkRead(now);
        await _context.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid userId, Guid notificationId, CancellationToken ct)
    {
        _context.Notifications.Remove(await Find(userId, notificationId, ct)); // soft delete
        await _context.SaveChangesAsync(ct);
    }

    // Someone else's notification is a 404, never a 403.
    private async Task<Domain.Entities.Notification> Find(Guid userId, Guid id, CancellationToken ct)
        => await _context.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, ct) ?? throw new NotFoundException("Notification", id);
}
