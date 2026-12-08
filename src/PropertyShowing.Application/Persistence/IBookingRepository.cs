using PropertyShowing.Domain.Entities;
using PropertyShowing.Domain.Enums;

namespace PropertyShowing.Application.Persistence;

public interface IBookingRepository
{
    Task<ShowingSlot?> GetSlotAsync(Guid slotId, CancellationToken cancellationToken);

    Task<int> TryReserveSeatsAsync(Guid slotId, int partySize, CancellationToken cancellationToken);

    Task<BookingCreationResult> CreateWithSeatReservationAsync(
        Booking booking,
        CancellationToken cancellationToken);

    Task<BookingTransitionResult> TransitionAsync(
        Guid bookingId,
        BookingStatus targetStatus,
        string actor,
        DateTimeOffset now,
        string reason,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<BookingHistory>?> GetHistoryAsync(Guid bookingId, CancellationToken cancellationToken);
}
