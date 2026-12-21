using TripMateAI.Domain.Common;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

/// <summary>Core trip aggregate. Phase 5 adds management behaviour; the shape here is what other modules rely on.</summary>
public class Trip : AuditableEntity
{
    private Trip() { }

    public string Name { get; private set; } = default!;
    public string Destination { get; private set; } = default!;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public GroupType GroupType { get; private set; }
    public decimal TotalBudget { get; private set; }
    public string Currency { get; private set; } = "INR";
    public TripStatus Status { get; private set; } = TripStatus.Planning;
    public string? Description { get; private set; }
    public string? CoverImageUrl { get; private set; }

    public ICollection<TripMember> Members { get; private set; } = new List<TripMember>();

    /// <summary>Creates a trip; the creator becomes its first TripManager.</summary>
    public static Trip Create(Guid creatorId, string name, string destination, DateOnly start, DateOnly end,
        GroupType groupType, decimal totalBudget, string currency, string? description = null)
    {
        Validate(name, destination, start, end, totalBudget, currency);
        var trip = new Trip();
        trip.Apply(name, destination, start, end, groupType, totalBudget, currency, description);
        trip.Members.Add(new TripMember(trip.Id, creatorId, TripRole.TripManager));
        return trip;
    }

    /// <summary>Edits the trip's details. Cancelled and archived trips must be restored first.</summary>
    public void Update(string name, string destination, DateOnly start, DateOnly end, GroupType groupType,
        decimal totalBudget, string currency, string? description)
    {
        if (Status is TripStatus.Cancelled or TripStatus.Archived)
            throw new DomainException("Restore the trip before editing it.");
        Validate(name, destination, start, end, totalBudget, currency);
        Apply(name, destination, start, end, groupType, totalBudget, currency, description);
    }

    public const int MaxMembers = 50;

    // ---- membership. The "always at least one manager" rule lives here so no caller can break it. ----

    public bool CanChangeMembers => Status is not (TripStatus.Cancelled or TripStatus.Archived);

    public TripMember AddMember(Guid userId, TripRole role)
    {
        if (!CanChangeMembers) throw new DomainException("Restore the trip before changing its members.");
        if (Members.Any(m => m.UserId == userId)) throw new DomainException("This person is already a member of the trip.");
        if (Members.Count >= MaxMembers) throw new DomainException($"A trip can have at most {MaxMembers} members.");
        var member = new TripMember(Id, userId, role);
        Members.Add(member);
        return member;
    }

    public void ChangeMemberRole(Guid userId, TripRole role)
    {
        if (!CanChangeMembers) throw new DomainException("Restore the trip before changing its members.");
        var member = Members.FirstOrDefault(m => m.UserId == userId) ?? throw new NotFoundException("Member", userId);
        if (member.Role == role) return;
        if (member.Role == TripRole.TripManager && ManagerCount == 1) throw new DomainException("A trip needs at least one manager. Make someone else a manager first.");
        member.SetRole(role);
    }

    /// <summary>Returns the member to be removed from storage; the trip keeps at least one manager.</summary>
    public TripMember RemoveMember(Guid userId)
    {
        var member = Members.FirstOrDefault(m => m.UserId == userId) ?? throw new NotFoundException("Member", userId);
        if (member.Role == TripRole.TripManager && ManagerCount == 1) throw new DomainException("A trip needs at least one manager. Make someone else a manager first.");
        Members.Remove(member);
        return member;
    }

    private int ManagerCount => Members.Count(m => m.Role == TripRole.TripManager);

    public int DurationDays => EndDate.DayNumber - StartDate.DayNumber + 1;

    // ---- lifecycle. Each Can* is the single rule used both to allow the action and to tell the UI it is available. ----

    public bool CanEdit => Status is not (TripStatus.Cancelled or TripStatus.Archived);

    /// <summary>A trip that has not finished can be cancelled.</summary>
    public bool CanCancel(DateOnly today) => EffectiveStatus(today) is TripStatus.Upcoming or TripStatus.Ongoing;

    /// <summary>Marking complete is for trips that have started.</summary>
    public bool CanComplete(DateOnly today) => EffectiveStatus(today) is TripStatus.Ongoing
        || (Status != TripStatus.Completed && EffectiveStatus(today) == TripStatus.Completed);

    /// <summary>Only finished (completed or cancelled) trips are archived.</summary>
    public bool CanArchive(DateOnly today) => EffectiveStatus(today) is TripStatus.Completed or TripStatus.Cancelled;

    public bool CanRestore => Status is TripStatus.Cancelled or TripStatus.Archived;

    public void Cancel(DateOnly today)
    {
        if (!CanCancel(today)) throw new DomainException("Only an upcoming or ongoing trip can be cancelled.");
        Status = TripStatus.Cancelled;
    }

    public void Complete(DateOnly today)
    {
        if (!CanComplete(today)) throw new DomainException("Only a trip that has started can be marked as completed.");
        Status = TripStatus.Completed;
    }

    public void Archive(DateOnly today)
    {
        if (!CanArchive(today)) throw new DomainException("Only a completed or cancelled trip can be archived.");
        Status = TripStatus.Archived;
    }

    /// <summary>Brings a cancelled or archived trip back; its status is then derived from its dates again.</summary>
    public void Restore()
    {
        if (!CanRestore) throw new DomainException("Only a cancelled or archived trip can be restored.");
        Status = TripStatus.Planning;
    }

    private static void Validate(string name, string destination, DateOnly start, DateOnly end, decimal totalBudget, string currency)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Trip name is required.");
        if (string.IsNullOrWhiteSpace(destination)) throw new DomainException("Destination is required.");
        if (start > end) throw new DomainException("Start date cannot be after end date.");
        if (totalBudget < 0) throw new DomainException("Budget cannot be negative.");
        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3) throw new DomainException("Currency must be a 3-letter code.");
    }

    private void Apply(string name, string destination, DateOnly start, DateOnly end, GroupType groupType,
        decimal totalBudget, string currency, string? description)
    {
        Name = name.Trim();
        Destination = destination.Trim();
        StartDate = start;
        EndDate = end;
        GroupType = groupType;
        TotalBudget = Math.Round(totalBudget, 2, MidpointRounding.AwayFromZero);
        Currency = currency.ToUpperInvariant();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    /// <summary>
    /// Status as of <paramref name="today"/>: explicit terminal states win, otherwise it is derived from the dates
    /// so a trip never needs a background job to become "Ongoing" or "Completed".
    /// </summary>
    public TripStatus EffectiveStatus(DateOnly today)
    {
        if (Status is TripStatus.Cancelled or TripStatus.Archived or TripStatus.Completed) return Status;
        if (EndDate < today) return TripStatus.Completed;
        if (StartDate <= today) return TripStatus.Ongoing;
        return TripStatus.Upcoming;
    }
}
