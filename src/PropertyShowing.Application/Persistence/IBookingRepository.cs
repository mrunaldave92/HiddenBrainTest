using PropertyShowing.Domain.Entities;

namespace PropertyShowing.Application.Persistence;

public interface IBookingRepository
{
    Task<int> TryReserveSeatsAsync(Guid slotId, int partySize, CancellationToken cancellationToken);

    Task<BookingCreationResult> CreateWithSeatReservationAsync(
        Booking booking,
        CancellationToken cancellationToken);
}
