namespace PropertyShowing.Application.Slots;

public sealed record SlotView(
    Guid Id,
    Guid PropertyId,
    DateTimeOffset StartsAt,
    int DurationMinutes,
    int Capacity,
    int SeatsBooked,
    int SeatsRemaining);
