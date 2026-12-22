namespace TripMateAI.Application.Interfaces;

/// <summary>Emails a reminder to everyone who still has an open (pending, unexpired) trip invitation.</summary>
public interface IInvitationReminderService
{
    /// <summary>
    /// Sends one email per invited address listing every trip still waiting for an answer.
    /// The emailed accept link holds a one-time token that is only stored hashed, so the reminder links to the
    /// signed-in Notifications page, where the invitations can be accepted or declined.
    /// </summary>
    /// <returns>The number of reminder emails sent.</returns>
    Task<int> SendRemindersAsync(string frontendBaseUrl, CancellationToken ct);
}
