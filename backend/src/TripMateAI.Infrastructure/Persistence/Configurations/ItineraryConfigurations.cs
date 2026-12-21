using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Infrastructure.Persistence.Configurations;

public class ItineraryConfiguration : IEntityTypeConfiguration<Itinerary>
{
    public void Configure(EntityTypeBuilder<Itinerary> b)
    {
        b.ToTable("Itineraries");
        b.HasKey(x => x.Id);
        b.Property(x => x.Summary).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Source).HasMaxLength(30).IsRequired();
        b.Property(x => x.PreferencesJson).IsRequired();
        b.HasOne<Trip>().WithOne().HasForeignKey<Itinerary>(x => x.TripId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.TripId).IsUnique();
        b.HasMany(x => x.Days).WithOne().HasForeignKey(d => d.ItineraryId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ItineraryDayConfiguration : IEntityTypeConfiguration<ItineraryDay>
{
    public void Configure(EntityTypeBuilder<ItineraryDay> b)
    {
        b.ToTable("ItineraryDays");
        b.HasKey(x => x.Id);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.HasIndex(x => new { x.ItineraryId, x.DayNumber }); // not unique: regenerated days are soft-deleted, not removed
        b.HasMany(x => x.Items).WithOne().HasForeignKey(i => i.ItineraryDayId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ItineraryItemConfiguration : IEntityTypeConfiguration<ItineraryItem>
{
    public void Configure(EntityTypeBuilder<ItineraryItem> b)
    {
        b.ToTable("ItineraryItems");
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.Address).HasMaxLength(300);
        b.Property(x => x.EstimatedCost).HasPrecision(18, 2);
        b.HasIndex(x => new { x.ItineraryDayId, x.OrderIndex });
    }
}
