using PropertyShowing.Application.Persistence;
using PropertyShowing.Domain.Entities;
using PropertyShowing.Domain.Enums;

namespace PropertyShowing.Application.Bookings;

public sealed class BookingService(IBookingRepository repository, TimeProvider timeProvider)
{
    public async Task<TransitionRequestStatus> TransitionAsync(
        Guid bookingId,
        BookingStatus targetStatus,
        string? actor,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (actor?.Trim().ToLowerInvariant() is not ("owner" or "renter")
            || targetStatus is not (BookingStatus.Cancelled or BookingStatus.Attended or BookingStatus.NoShow)
            || string.IsNullOrWhiteSpace(reason)
            || reason.Length > 500)
        {
            return TransitionRequestStatus.InvalidInput;
        }

        try
        {
            var result = await repository.TransitionAsync(
                bookingId,
                targetStatus,
                actor,
                timeProvider.GetUtcNow(),
                reason,
                cancellationToken);
            return result switch
            {
                BookingTransitionResult.Applied => TransitionRequestStatus.Applied,
                BookingTransitionResult.BookingNotFound => TransitionRequestStatus.BookingNotFound,
                BookingTransitionResult.StorageUnavailable => TransitionRequestStatus.StorageUnavailable,
                _ => throw new InvalidOperationException("Unsupported booking transition result.")
            };
        }
        catch (ArgumentException)
        {
            return TransitionRequestStatus.InvalidInput;
        }
        catch (InvalidOperationException)
        {
            return TransitionRequestStatus.Conflict;
        }
    }

    public async Task<IReadOnlyList<BookingHistoryView>?> GetHistoryAsync(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var history = await repository.GetHistoryAsync(bookingId, cancellationToken);
        return history?.Select(x => new BookingHistoryView(
            x.FromStatus?.ToString(),
            x.ToStatus.ToString(),
            new DateTimeOffset(DateTime.SpecifyKind(x.OccurredAtUtc, DateTimeKind.Utc)),
            x.Actor,
            x.Reason,
            x.Sequence)).ToArray();
    }

    public async Task<(BookingRequestStatus Status, BookingView? Booking)> CreateAsync(
        Guid slotId,
        string? renterEmail,
        int partySize,
        CancellationToken cancellationToken)
    {
        var slot = await repository.GetSlotAsync(slotId, cancellationToken);
        if (slot is null)
        {
            return (BookingRequestStatus.SlotNotFound, null);
        }

        Booking booking;
        try
        {
            var startsAt = new DateTimeOffset(DateTime.SpecifyKind(slot.StartsAtUtc, DateTimeKind.Utc));
            booking = Booking.Create(slotId, renterEmail ?? string.Empty, partySize, startsAt, timeProvider.GetUtcNow());
        }
        catch (ArgumentException)
        {
            return (BookingRequestStatus.InvalidInput, null);
        }

        var result = await repository.CreateWithSeatReservationAsync(booking, cancellationToken);
        var status = result switch
        {
            BookingCreationResult.Created => BookingRequestStatus.Created,
            BookingCreationResult.SlotNotFound => BookingRequestStatus.SlotNotFound,
            BookingCreationResult.CapacityExceeded => BookingRequestStatus.CapacityExceeded,
            BookingCreationResult.DuplicateActiveBooking => BookingRequestStatus.DuplicateActiveBooking,
            BookingCreationResult.StorageUnavailable => BookingRequestStatus.StorageUnavailable,
            _ => throw new InvalidOperationException("Unsupported booking persistence result.")
        };

        return status == BookingRequestStatus.Created
            ? (status, new BookingView(
                booking.Id,
                booking.SlotId,
                booking.RenterEmailNormalized,
                booking.PartySize,
                new DateTimeOffset(DateTime.SpecifyKind(booking.SlotStartsAtUtc, DateTimeKind.Utc)),
                booking.Status.ToString()))
            : (status, null);
    }
}
