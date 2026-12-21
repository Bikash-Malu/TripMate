using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Infrastructure.Persistence.Configurations;

public class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> b)
    {
        b.ToTable("Trips");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Destination).HasMaxLength(200).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.TotalBudget).HasPrecision(18, 2);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.CoverImageUrl).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.GroupType).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.StartDate, x.EndDate });
        b.HasMany(x => x.Members).WithOne().HasForeignKey(m => m.TripId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TripMemberConfiguration : IEntityTypeConfiguration<TripMember>
{
    public void Configure(EntityTypeBuilder<TripMember> b)
    {
        b.ToTable("TripMembers");
        b.HasKey(x => x.Id);
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        // A user can be a member of a trip only once. Removed (soft-deleted) rows are excluded so someone can be re-added later.
        b.HasIndex(x => new { x.TripId, x.UserId }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => x.UserId);
    }
}
