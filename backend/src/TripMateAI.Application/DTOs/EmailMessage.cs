namespace TripMateAI.Application.DTOs;

/// <summary>An email waiting in the queue. The queue consumer turns it into a real message.</summary>
public sealed record EmailMessage(string To, string Subject, string HtmlBody);
