using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TripMateAI.Domain.Entities;

namespace TripMateAI.Infrastructure.Persistence.Configurations;

public class TripDocumentConfiguration : IEntityTypeConfiguration<TripDocument>
{
    public void Configure(EntityTypeBuilder<TripDocument> b)
    {
        b.ToTable("TripDocuments");
        b.HasKey(x => x.Id);
        b.Property(x => x.FileName).HasMaxLength(TripDocument.MaxFileNameLength).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(60).IsRequired();
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
        b.HasOne<Trip>().WithMany().HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UploadedById).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => x.TripId);
    }
}
