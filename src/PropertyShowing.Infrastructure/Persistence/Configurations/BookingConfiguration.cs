using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PropertyShowing.Domain.Entities;

namespace PropertyShowing.Infrastructure.Persistence.Configurations;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.RenterEmailNormalized).HasMaxLength(320).IsRequired();
        builder.Property(x => x.PartySize).IsRequired();
        builder.Property(x => x.SlotStartsAtUtc)
            .HasConversion(UtcDateTimeConversion.ToUtcTicks)
            .HasColumnType("INTEGER")
            .IsRequired();
        builder.Property(x => x.Status).IsRequired();

        builder.HasOne<ShowingSlot>()
            .WithMany()
            .HasForeignKey(x => x.SlotId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.SlotId, x.RenterEmailNormalized })
            .IsUnique()
            .HasDatabaseName("IX_Bookings_Confirmed_Slot_Renter")
            .HasFilter("\"Status\" = 0");

        builder.HasMany(x => x.History)
            .WithOne()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.History)
            .HasField("_history")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
