namespace PropertyShowing.Application.Bookings;

public enum BookingRequestStatus
{
    Created,
    InvalidInput,
    SlotNotFound,
    CapacityExceeded,
    DuplicateActiveBooking,
    StorageUnavailable
}
