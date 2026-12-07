namespace PropertyShowing.Domain.Entities;

public sealed class ShowingSlot
{
    private ShowingSlot()
    {
    }

    private ShowingSlot(Guid propertyId, DateTimeOffset startsAt, int durationMinutes, int capacity)
    {
        Id = Guid.NewGuid();
        PropertyId = propertyId;
        StartsAtUtc = startsAt.UtcDateTime;
        DurationMinutes = durationMinutes;
        Capacity = capacity;
    }

    public Guid Id { get; private set; }

    public Guid PropertyId { get; private set; }

    public DateTime StartsAtUtc { get; private set; }

    public int DurationMinutes { get; private set; }

    public int Capacity { get; private set; }

    public int SeatsBooked { get; private set; }

    public int SeatsRemaining => Capacity - SeatsBooked;

    public static ShowingSlot Create(
        Guid propertyId,
        DateTimeOffset startsAt,
        int durationMinutes,
        int capacity,
        DateTimeOffset now)
    {
        if (propertyId == Guid.Empty)
        {
            throw new ArgumentException("Property is required.", nameof(propertyId));
        }

        if (durationMinutes is < 15 or > 120)
        {
            throw new ArgumentOutOfRangeException(nameof(durationMinutes), "Duration must be between 15 and 120 minutes.");
        }

        if (capacity is < 1 or > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be between 1 and 20.");
        }

        if (startsAt <= now)
        {
            throw new ArgumentException("Slot must start in the future.", nameof(startsAt));
        }

        return new ShowingSlot(propertyId, startsAt, durationMinutes, capacity);
    }

    public void ReserveSeats(int count)
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "At least one seat must be reserved.");
        }

        if (count > SeatsRemaining)
        {
            throw new InvalidOperationException("The slot does not have enough seats remaining.");
        }

        SeatsBooked += count;
    }
}
