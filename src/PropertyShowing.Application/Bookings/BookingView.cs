namespace PropertyShowing.Application.Bookings;

public sealed record BookingView(
    Guid Id,
    Guid SlotId,
    string RenterEmail,
    int PartySize,
    DateTimeOffset StartsAt,
    string Status);
