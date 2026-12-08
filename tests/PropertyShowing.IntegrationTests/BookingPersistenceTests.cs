using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PropertyShowing.Application.Persistence;
using PropertyShowing.Domain.Entities;
using PropertyShowing.Domain.Enums;
using PropertyShowing.Infrastructure.Persistence;
using PropertyShowing.Infrastructure.Repositories;

namespace PropertyShowing.IntegrationTests;

public sealed class BookingPersistenceTests : IAsyncLifetime
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"property-showing-{Guid.NewGuid():N}");
    private string DatabasePath => Path.Combine(_directory, "booking-tests.db");

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task Migration_creates_the_booking_schema()
    {
        await using var context = CreateContext();

        var tables = await ReadTableNamesAsync(context);

        Assert.Contains("ShowingSlots", tables);
        Assert.Contains("Bookings", tables);
        Assert.Contains("BookingHistories", tables);
        Assert.NotEmpty(await context.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task Conditional_seat_update_returns_zero_when_capacity_is_insufficient()
    {
        var slot = await AddSlotAsync(capacity: 2);
        await using var context = CreateContext();
        var repository = new BookingRepository(context);

        var affectedRows = await repository.TryReserveSeatsAsync(slot.Id, partySize: 3, CancellationToken.None);

        Assert.Equal(0, affectedRows);
        var persisted = await context.ShowingSlots.SingleAsync(x => x.Id == slot.Id);
        Assert.Equal(0, persisted.SeatsBooked);
        Assert.Equal(1, await repository.TryReserveSeatsAsync(slot.Id, partySize: 2, CancellationToken.None));
        Assert.Equal(0, await repository.TryReserveSeatsAsync(slot.Id, partySize: 1, CancellationToken.None));
    }

    [Fact]
    public async Task Booking_write_persists_normalized_email_and_initial_history_atomically()
    {
        var slot = await AddSlotAsync(capacity: 4);
        await using (var context = CreateContext())
        {
            var repository = new BookingRepository(context);
            var result = await repository.CreateWithSeatReservationAsync(CreateBooking(slot.Id, " Renter@Example.COM ", 2), CancellationToken.None);

            Assert.Equal(BookingCreationResult.Created, result);
        }

        await using var verificationContext = CreateContext();
        var persisted = await verificationContext.Bookings
            .Include(x => x.History)
            .SingleAsync();

        Assert.Equal("renter@example.com", persisted.RenterEmailNormalized);
        Assert.Equal(BookingStatus.Confirmed, persisted.Status);
        Assert.Equal(2, persisted.PartySize);
        Assert.Equal(2, await verificationContext.ShowingSlots.Select(x => x.SeatsBooked).SingleAsync());
        var history = Assert.Single(persisted.History);
        Assert.Null(history.FromStatus);
        Assert.Equal(BookingStatus.Confirmed, history.ToStatus);
        Assert.Equal("renter", history.Actor);
        Assert.Equal("Booking created", history.Reason);
        Assert.Equal(DateTimeKind.Utc, persisted.SlotStartsAtUtc.Kind);
        Assert.Equal(DateTimeKind.Utc, history.OccurredAtUtc.Kind);
    }

    [Fact]
    public async Task Booking_write_reports_missing_slot_or_insufficient_capacity()
    {
        var slot = await AddSlotAsync(capacity: 2);
        await using var context = CreateContext();
        var repository = new BookingRepository(context);

        var missing = await repository.CreateWithSeatReservationAsync(
            CreateBooking(Guid.NewGuid(), "renter@example.com", 1),
            CancellationToken.None);
        var full = await repository.CreateWithSeatReservationAsync(
            CreateBooking(slot.Id, "renter@example.com", 3),
            CancellationToken.None);

        Assert.Equal(BookingCreationResult.SlotNotFound, missing);
        Assert.Equal(BookingCreationResult.CapacityExceeded, full);
        Assert.Empty(await context.Bookings.ToListAsync());
    }

    [Fact]
    public async Task Unique_active_booking_constraint_rolls_back_the_extra_seat_reservation()
    {
        var slot = await AddSlotAsync(capacity: 5);
        await using (var context = CreateContext())
        {
            var repository = new BookingRepository(context);

            Assert.Equal(BookingCreationResult.Created,
                await repository.CreateWithSeatReservationAsync(CreateBooking(slot.Id, "renter@example.com", 2), CancellationToken.None));
            Assert.Equal(BookingCreationResult.DuplicateActiveBooking,
                await repository.CreateWithSeatReservationAsync(CreateBooking(slot.Id, "RENTER@example.com", 1), CancellationToken.None));

            Assert.Equal(2, await context.ShowingSlots.Select(x => x.SeatsBooked).SingleAsync());
            Assert.Single(await context.Bookings.ToListAsync());
            Assert.Single(await context.BookingHistories.ToListAsync());
        }

        await using var cancellationContext = CreateContext();
        var existing = await cancellationContext.Bookings.Include(x => x.History).SingleAsync();
        existing.TransitionTo(BookingStatus.Cancelled, "renter", SlotStartsAt.AddTicks(-1), "Schedule changed");
        await cancellationContext.SaveChangesAsync();

        var rebookingRepository = new BookingRepository(cancellationContext);
        Assert.Equal(BookingCreationResult.Created,
            await rebookingRepository.CreateWithSeatReservationAsync(CreateBooking(slot.Id, "renter@example.com", 1), CancellationToken.None));
    }

    [Fact]
    public async Task Failed_history_insert_rolls_back_seats_booking_and_history()
    {
        var slot = await AddSlotAsync(capacity: 3);
        await using (var context = CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectBookingHistory BEFORE INSERT ON BookingHistories BEGIN SELECT RAISE(ABORT, 'history write rejected'); END;");
            var repository = new BookingRepository(context);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
                repository.CreateWithSeatReservationAsync(CreateBooking(slot.Id, "renter@example.com", 2), CancellationToken.None));
            Assert.IsType<SqliteException>(exception.InnerException);
        }

        await using var verificationContext = CreateContext();
        Assert.Equal(0, await verificationContext.ShowingSlots.Select(x => x.SeatsBooked).SingleAsync());
        Assert.Empty(await verificationContext.Bookings.ToListAsync());
        Assert.Empty(await verificationContext.BookingHistories.ToListAsync());
    }

    private BookingDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<BookingDbContext>()
            .UseSqlite($"Data Source={DatabasePath};Foreign Keys=True;Pooling=False")
            .Options;
        return new BookingDbContext(options);
    }

    private async Task<ShowingSlot> AddSlotAsync(int capacity)
    {
        await using var context = CreateContext();
        var slot = ShowingSlot.Create(
            Guid.NewGuid(),
            SlotStartsAt,
            durationMinutes: 30,
            capacity,
            Now);

        context.ShowingSlots.Add(slot);
        await context.SaveChangesAsync();
        return slot;
    }

    private static Booking CreateBooking(Guid slotId, string email, int partySize) =>
        Booking.Create(slotId, email, partySize, SlotStartsAt, Now);

    private static async Task<List<string>> ReadTableNamesAsync(BookingDbContext context)
    {
        var names = new List<string>();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table';";
        if (command.Connection!.State != System.Data.ConnectionState.Open)
        {
            await context.Database.OpenConnectionAsync();
        }

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static readonly DateTimeOffset Now = new(2035, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SlotStartsAt = Now.AddHours(2);
}
