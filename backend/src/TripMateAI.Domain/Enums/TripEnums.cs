namespace TripMateAI.Domain.Enums;

public enum TripStatus { Planning = 0, Upcoming = 1, Ongoing = 2, Completed = 3, Cancelled = 4, Archived = 5 }
public enum GroupType { Solo = 0, Couple = 1, Family = 2, Friends = 3, Business = 4 }
public enum InvitationStatus { Pending = 0, Accepted = 1, Rejected = 2, Cancelled = 3, Expired = 4 }
public enum PaymentStatus { Pending = 0, PartiallyPaid = 1, Paid = 2, Cancelled = 3 }
public enum ExpenseCategory { Accommodation = 0, Transportation = 1, Food = 2, Shopping = 3, Activities = 4, Tickets = 5, Other = 6 }
