using AutoShine.Models.Entities;
using AutoShine.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AutoShine.Data.Configurations;

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.HasKey(b => b.Id);

        builder.Property(b => b.Status)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(b => b.Notes).HasMaxLength(500);
        builder.Property(b => b.Price).HasColumnType("decimal(18,2)");
        builder.Property(b => b.LaborCost).HasColumnType("decimal(18,2)");
        builder.Property(b => b.PartsCost).HasColumnType("decimal(18,2)");
        builder.Property(b => b.CustomDescription).HasMaxLength(500);
        builder.Ignore(b => b.IsCustom);

        // Optional: custom services have no catalogue package.
        builder.HasOne(b => b.Package)
            .WithMany(p => p.Bookings)
            .HasForeignKey(b => b.PackageId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        // Review (one-to-one with booking)
        builder.HasOne(b => b.Review)
            .WithOne(r => r.Booking)
            .HasForeignKey<Review>(r => r.BookingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
