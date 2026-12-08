namespace PropertyShowing.Application.Bookings;

public sealed record BookingHistoryView(
    string? FromStatus,
    string ToStatus,
    DateTimeOffset OccurredAtUtc,
    string Actor,
    string Reason,
    int Sequence);
