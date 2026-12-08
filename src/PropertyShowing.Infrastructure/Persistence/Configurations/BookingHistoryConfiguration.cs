using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PropertyShowing.Domain.Entities;

namespace PropertyShowing.Infrastructure.Persistence.Configurations;

internal sealed class BookingHistoryConfiguration : IEntityTypeConfiguration<BookingHistory>
{
    public void Configure(EntityTypeBuilder<BookingHistory> builder)
    {
        builder.ToTable("BookingHistories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.FromStatus);
        builder.Property(x => x.ToStatus).IsRequired();
        builder.Property(x => x.OccurredAtUtc)
            .HasConversion(UtcDateTimeConversion.ToUtcTicks)
            .HasColumnType("INTEGER")
            .IsRequired();
        builder.Property(x => x.Actor).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Sequence).IsRequired();

        builder.HasIndex(x => new { x.BookingId, x.Sequence }).IsUnique();
    }
}
