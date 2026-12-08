using PropertyShowing.Domain.Enums;

namespace PropertyShowing.Domain.Entities;

public sealed class BookingHistory
{
    private BookingHistory()
    {
    }

    private BookingHistory(
        Guid bookingId,
        BookingStatus? fromStatus,
        BookingStatus toStatus,
        DateTimeOffset occurredAt,
        string actor,
        string reason,
        int sequence)
    {
        Id = Guid.NewGuid();
        BookingId = bookingId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        OccurredAtUtc = occurredAt.UtcDateTime;
        Actor = actor;
        Reason = reason;
        Sequence = sequence;
    }

    public Guid Id { get; private set; }

    public Guid BookingId { get; private set; }

    public BookingStatus? FromStatus { get; private set; }

    public BookingStatus ToStatus { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    public string Actor { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;

    public int Sequence { get; private set; }

    internal static BookingHistory Create(
        Guid bookingId,
        BookingStatus? fromStatus,
        BookingStatus toStatus,
        DateTimeOffset occurredAt,
        string actor,
        string reason,
        int sequence) =>
        new(bookingId, fromStatus, toStatus, occurredAt, actor, reason, sequence);
}
