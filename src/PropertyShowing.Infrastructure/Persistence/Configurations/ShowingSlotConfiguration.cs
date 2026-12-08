using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PropertyShowing.Domain.Entities;

namespace PropertyShowing.Infrastructure.Persistence.Configurations;

internal sealed class ShowingSlotConfiguration : IEntityTypeConfiguration<ShowingSlot>
{
    public void Configure(EntityTypeBuilder<ShowingSlot> builder)
    {
        builder.ToTable("ShowingSlots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.PropertyId).IsRequired();
        builder.Property(x => x.StartsAtUtc)
            .HasConversion(UtcDateTimeConversion.ToUtcTicks)
            .HasColumnType("INTEGER")
            .IsRequired();
        builder.Property(x => x.DurationMinutes).IsRequired();
        builder.Property(x => x.Capacity).IsRequired();
        builder.Property(x => x.SeatsBooked).HasDefaultValue(0).IsRequired();
        builder.Ignore(x => x.SeatsRemaining);
    }
}
