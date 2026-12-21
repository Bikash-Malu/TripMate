using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Infrastructure.Persistence.Configurations;

public class BudgetAllocationConfiguration : IEntityTypeConfiguration<BudgetAllocation>
{
    public void Configure(EntityTypeBuilder<BudgetAllocation> b)
    {
        b.ToTable("BudgetAllocations");
        b.HasKey(x => x.Id);
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
        b.HasOne<Trip>().WithMany().HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Cascade);
        // Replaced allocations are soft-deleted, so uniqueness applies to live rows only.
        b.HasIndex(x => new { x.TripId, x.Category }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public class ContributionConfiguration : IEntityTypeConfiguration<Contribution>
{
    public void Configure(EntityTypeBuilder<Contribution> b)
    {
        b.ToTable("Contributions");
        b.HasKey(x => x.Id);
        b.Ignore(x => x.Paid); b.Ignore(x => x.Outstanding); b.Ignore(x => x.Status);
        b.HasOne<Trip>().WithMany().HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x => x.Payments).WithOne().HasForeignKey(p => p.ContributionId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.TripId, x.UserId }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("Payments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Note).HasMaxLength(300);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedById).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => x.ContributionId);
    }
}
