using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Infrastructure.Persistence.Configurations;

public class FavoriteConfiguration : IEntityTypeConfiguration<Favorite>
{
    public void Configure(EntityTypeBuilder<Favorite> b)
    {
        b.ToTable("Favorites");
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.NormalizedName).HasMaxLength(200);
        b.Property(x => x.Note).HasMaxLength(300);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Trip>().WithMany().HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Cascade);
        // One favorite per destination name and per trip, among live rows (removing one soft-deletes it).
        b.HasIndex(x => new { x.UserId, x.NormalizedName }).IsUnique().HasFilter("[IsDeleted] = 0 AND [NormalizedName] IS NOT NULL");
        b.HasIndex(x => new { x.UserId, x.TripId }).IsUnique().HasFilter("[IsDeleted] = 0 AND [TripId] IS NOT NULL");
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("Notifications");
        b.HasKey(x => x.Id);
        b.Ignore(x => x.IsRead);
        b.Property(x => x.Type).HasMaxLength(40).IsRequired();
        b.Property(x => x.Message).HasMaxLength(300).IsRequired();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
    }
}
