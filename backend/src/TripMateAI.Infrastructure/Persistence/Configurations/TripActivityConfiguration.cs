using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Infrastructure.Persistence.Configurations;

public class TripActivityConfiguration : IEntityTypeConfiguration<TripActivity>
{
    public void Configure(EntityTypeBuilder<TripActivity> b)
    {
        b.ToTable("TripActivities");
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasMaxLength(40).IsRequired();
        b.Property(x => x.Message).HasMaxLength(300).IsRequired();
        b.HasOne<Trip>().WithMany().HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => new { x.TripId, x.CreatedAt });
    }
}
