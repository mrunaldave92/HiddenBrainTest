using Microsoft.EntityFrameworkCore;
using PropertyShowing.Domain.Entities;

namespace PropertyShowing.Infrastructure.Persistence;

public sealed class BookingDbContext(DbContextOptions<BookingDbContext> options) : DbContext(options)
{
    public DbSet<ShowingSlot> ShowingSlots => Set<ShowingSlot>();

    public DbSet<Booking> Bookings => Set<Booking>();

    public DbSet<BookingHistory> BookingHistories => Set<BookingHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);
    }
}
