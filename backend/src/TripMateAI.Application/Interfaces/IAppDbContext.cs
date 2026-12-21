using Microsoft.EntityFrameworkCore;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Application.Interfaces;

/// <summary>Persistence abstraction. DbSets are added per feature as entities are introduced.</summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<UserProfile> UserProfiles { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Trip> Trips { get; }
    DbSet<TripMember> TripMembers { get; }
    DbSet<Itinerary> Itineraries { get; }
    DbSet<TripActivity> TripActivities { get; }
    DbSet<TripInvitation> TripInvitations { get; }
    DbSet<BudgetAllocation> BudgetAllocations { get; }
    DbSet<Contribution> Contributions { get; }
    DbSet<Payment> Payments { get; }
    DbSet<Expense> Expenses { get; }
    DbSet<ExpenseShare> ExpenseShares { get; }
    DbSet<Settlement> Settlements { get; }
    DbSet<Favorite> Favorites { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<TripDocument> TripDocuments { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface ICurrentUser
{
    Guid? UserId { get; }
    bool IsAuthenticated { get; }
}

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}

