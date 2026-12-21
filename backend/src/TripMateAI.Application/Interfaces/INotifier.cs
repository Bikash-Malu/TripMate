namespace TripMateAI.Application.Interfaces;

/// <summary>
/// Queues in-app notifications. They are added to the current unit of work, so they are saved by the caller's own
/// SaveChanges: a notification exists if and only if the change it describes was saved. The actor is never notified of their own action.
/// </summary>
public interface INotifier
{
    /// <param name="message">May contain <c>{actor}</c>, replaced with the actor's full name.</param>
    Task NotifyAsync(Guid actorId, IEnumerable<Guid> recipients, string type, string message, Guid? tripId, CancellationToken ct);
}
