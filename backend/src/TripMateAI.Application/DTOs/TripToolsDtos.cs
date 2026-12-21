namespace TripMateAI.Application.DTOs;

// ---- Documents ----
public sealed record DocumentDto(Guid Id, string FileName, string Category, string ContentType, long SizeBytes,
    Guid UploadedById, string UploadedByName, DateTime UploadedAtUtc, bool CanDelete);

public sealed record DocumentsDto(Guid TripId, IReadOnlyList<DocumentDto> Documents, bool IsOpen, long MaxBytes, int MaxDocuments,
    IReadOnlyList<string> AllowedExtensions);

public sealed record DocumentDownload(Stream Content, string FileName, string ContentType);

// ---- Analytics ----
public sealed record DailySpendDto(DateOnly Date, decimal Amount);
public sealed record PersonSpendDto(Guid UserId, string Name, bool IsMember, decimal Paid, decimal Share);
public sealed record ContributionProgressDto(decimal Target, decimal Paid, decimal Outstanding, int PeopleCount, int PaidInFullCount);

/// <summary>All money is in the trip's currency. Remaining is negative when the trip is over budget.</summary>
public sealed record TripAnalyticsDto(
    Guid TripId, string Currency, decimal Budget, decimal Spent, decimal Remaining, decimal ItineraryEstimate,
    int ExpenseCount, int DayCount, int MemberCount, decimal AveragePerDay, decimal AveragePerPerson,
    IReadOnlyList<CategorySpendDto> ByCategory, IReadOnlyList<DailySpendDto> ByDate, IReadOnlyList<PersonSpendDto> ByPerson,
    ContributionProgressDto Contributions);

// ---- Assistant ----
public sealed record AssistantTurnDto(string Role, string Text);
public sealed record AssistantRequest(string Message, IReadOnlyList<AssistantTurnDto>? History);
public sealed record AssistantReplyDto(string Reply);
