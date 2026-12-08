namespace PropertyShowing.Application.Persistence;

public enum BookingCreationResult
{
    Created,
    SlotNotFound,
    CapacityExceeded,
    DuplicateActiveBooking,
    StorageUnavailable
}
