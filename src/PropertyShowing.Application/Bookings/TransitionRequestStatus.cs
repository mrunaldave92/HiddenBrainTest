namespace PropertyShowing.Application.Bookings;

public enum TransitionRequestStatus
{
    Applied,
    InvalidInput,
    BookingNotFound,
    Conflict,
    StorageUnavailable
}
