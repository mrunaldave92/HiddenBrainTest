using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PropertyShowing.Application.Persistence;
using PropertyShowing.Domain.Entities;
using PropertyShowing.Domain.Enums;
using PropertyShowing.Infrastructure.Persistence;

namespace PropertyShowing.Infrastructure.Repositories;

public sealed class BookingRepository(BookingDbContext context) : IBookingRepository
{
    private const int MaxWriteAttempts = 4;

    public Task<ShowingSlot?> GetSlotAsync(Guid slotId, CancellationToken cancellationToken) =>
        context.ShowingSlots.AsNoTracking().SingleOrDefaultAsync(x => x.Id == slotId, cancellationToken);

    public Task<int> TryReserveSeatsAsync(
        Guid slotId,
        int partySize,
        CancellationToken cancellationToken) =>
        ReserveSeatsCoreAsync(slotId, partySize, cancellationToken);

    public async Task<BookingTransitionResult> TransitionAsync(
        Guid bookingId,
        BookingStatus targetStatus,
        string actor,
        DateTimeOffset now,
        string reason,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxWriteAttempts; attempt++)
        {
            try
            {
                return await TransitionOnceAsync(bookingId, targetStatus, actor, now, reason, cancellationToken);
            }
            catch (Exception exception) when (IsSqliteBusy(exception))
            {
                context.ChangeTracker.Clear();
                if (attempt == MaxWriteAttempts - 1)
                {
                    return BookingTransitionResult.StorageUnavailable;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(20 * (attempt + 1)), cancellationToken);
            }
        }

        return BookingTransitionResult.StorageUnavailable;
    }

    public async Task<IReadOnlyList<BookingHistory>?> GetHistoryAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var exists = await context.Bookings.AnyAsync(x => x.Id == bookingId, cancellationToken);
        if (!exists)
        {
            return null;
        }

        return await context.BookingHistories.AsNoTracking()
            .Where(x => x.BookingId == bookingId)
            .OrderBy(x => x.Sequence)
            .ToListAsync(cancellationToken);
    }

    public async Task<BookingCreationResult> CreateWithSeatReservationAsync(
        Booking booking,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxWriteAttempts; attempt++)
        {
            try
            {
                return await CreateOnceAsync(booking, cancellationToken);
            }
            catch (Exception exception) when (IsSqliteBusy(exception))
            {
                context.ChangeTracker.Clear();
                if (attempt == MaxWriteAttempts - 1)
                {
                    return BookingCreationResult.StorageUnavailable;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(20 * (attempt + 1)), cancellationToken);
            }
        }

        return BookingCreationResult.StorageUnavailable;
    }

    private async Task<BookingCreationResult> CreateOnceAsync(Booking booking, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var reserved = await ReserveSeatsCoreAsync(booking.SlotId, booking.PartySize, cancellationToken);
            if (reserved == 0)
            {
                var slotExists = await context.ShowingSlots.AnyAsync(x => x.Id == booking.SlotId, cancellationToken);
                await transaction.RollbackAsync(CancellationToken.None);
                return slotExists ? BookingCreationResult.CapacityExceeded : BookingCreationResult.SlotNotFound;
            }

            context.Bookings.Add(booking);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return BookingCreationResult.Created;
        }
        catch (DbUpdateException exception) when (IsDuplicateActiveBooking(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            context.ChangeTracker.Clear();
            return BookingCreationResult.DuplicateActiveBooking;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            context.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<BookingTransitionResult> TransitionOnceAsync(
        Guid bookingId,
        BookingStatus targetStatus,
        string actor,
        DateTimeOffset now,
        string reason,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var booking = await context.Bookings.Include(x => x.History)
                .SingleOrDefaultAsync(x => x.Id == bookingId, cancellationToken);
            if (booking is null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return BookingTransitionResult.BookingNotFound;
            }

            booking.TransitionTo(targetStatus, actor, now, reason);
            if (targetStatus == BookingStatus.Cancelled)
            {
                var released = await context.ShowingSlots
                    .Where(x => x.Id == booking.SlotId && x.SeatsBooked >= booking.PartySize)
                    .ExecuteUpdateAsync(update => update.SetProperty(
                        x => x.SeatsBooked,
                        x => x.SeatsBooked - booking.PartySize), cancellationToken);
                if (released != 1)
                {
                    throw new InvalidDataException("The slot seat counter is inconsistent with the booking.");
                }
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return BookingTransitionResult.Applied;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            context.ChangeTracker.Clear();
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

    private static bool IsSqliteBusy(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqliteException && sqliteException.SqliteErrorCode is 5 or 6)
            {
                return true;
            }
        }

        return false;
    }
}
