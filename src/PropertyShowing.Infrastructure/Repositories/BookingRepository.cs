using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PropertyShowing.Application.Persistence;
using PropertyShowing.Domain.Entities;
using PropertyShowing.Infrastructure.Persistence;

namespace PropertyShowing.Infrastructure.Repositories;

public sealed class BookingRepository(BookingDbContext context) : IBookingRepository
{
    public Task<int> TryReserveSeatsAsync(
        Guid slotId,
        int partySize,
        CancellationToken cancellationToken) =>
        ReserveSeatsCoreAsync(slotId, partySize, cancellationToken);

    public async Task<BookingCreationResult> CreateWithSeatReservationAsync(
        Booking booking,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var reserved = await ReserveSeatsCoreAsync(booking.SlotId, booking.PartySize, cancellationToken);

        if (reserved == 0)
        {
            var slotExists = await context.ShowingSlots.AnyAsync(x => x.Id == booking.SlotId, cancellationToken);
            await transaction.RollbackAsync(CancellationToken.None);
            return slotExists ? BookingCreationResult.CapacityExceeded : BookingCreationResult.SlotNotFound;
        }

        context.Bookings.Add(booking);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return BookingCreationResult.Created;
        }
        catch (DbUpdateException exception) when (IsDuplicateActiveBooking(exception))
        {
            await RollbackAndResetAsync(transaction, booking, cancellationToken);
            return BookingCreationResult.DuplicateActiveBooking;
        }
        catch
        {
            await RollbackAndResetAsync(transaction, booking, cancellationToken);
            throw;
        }
    }

    private async Task<int> ReserveSeatsCoreAsync(
        Guid slotId,
        int partySize,
        CancellationToken cancellationToken)
    {
        if (partySize < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(partySize), "At least one seat must be reserved.");
        }

        var affectedRows = await context.ShowingSlots
            .Where(slot => slot.Id == slotId && slot.SeatsBooked + partySize <= slot.Capacity)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    slot => slot.SeatsBooked,
                    slot => slot.SeatsBooked + partySize),
                cancellationToken);

        if (affectedRows > 0)
        {
            await ReloadTrackedSlotAsync(slotId, cancellationToken);
        }

        return affectedRows;
    }

    private async Task RollbackAndResetAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        Booking booking,
        CancellationToken cancellationToken)
    {
        await transaction.RollbackAsync(CancellationToken.None);
        DetachBooking(booking);
        await ReloadTrackedSlotAsync(booking.SlotId, cancellationToken);
    }

    private void DetachBooking(Booking booking)
    {
        context.Entry(booking).State = EntityState.Detached;
        foreach (var history in booking.History)
        {
            context.Entry(history).State = EntityState.Detached;
        }
    }

    private async Task ReloadTrackedSlotAsync(Guid slotId, CancellationToken cancellationToken)
    {
        var entry = context.ChangeTracker.Entries<ShowingSlot>()
            .FirstOrDefault(x => x.Entity.Id == slotId);
        if (entry is not null)
        {
            await entry.ReloadAsync(cancellationToken);
        }
    }

    private static bool IsDuplicateActiveBooking(DbUpdateException exception)
    {
        if (exception.InnerException is not SqliteException sqliteException
            || sqliteException.SqliteExtendedErrorCode != 2067)
        {
            return false;
        }

        return sqliteException.Message.Contains("Bookings.SlotId", StringComparison.Ordinal)
            && sqliteException.Message.Contains("Bookings.RenterEmailNormalized", StringComparison.Ordinal);
    }
}
