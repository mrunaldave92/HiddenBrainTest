using System.Collections.ObjectModel;
using System.Net.Mail;
using PropertyShowing.Domain.Enums;

namespace PropertyShowing.Domain.Entities;

public sealed class Booking
{
    private readonly List<BookingHistory> _history = [];

    private Booking()
    {
    }

    private Booking(Guid slotId, string renterEmailNormalized, int partySize, DateTime slotStartsAtUtc)
    {
        Id = Guid.NewGuid();
        SlotId = slotId;
        RenterEmailNormalized = renterEmailNormalized;
        PartySize = partySize;
        SlotStartsAtUtc = slotStartsAtUtc;
        Status = BookingStatus.Confirmed;
    }

    public Guid Id { get; private set; }

    public Guid SlotId { get; private set; }

    public string RenterEmailNormalized { get; private set; } = string.Empty;

    public int PartySize { get; private set; }

    public DateTime SlotStartsAtUtc { get; private set; }

    public BookingStatus Status { get; private set; }

    public IReadOnlyCollection<BookingHistory> History => new ReadOnlyCollection<BookingHistory>(_history);

    public static Booking Create(
        Guid slotId,
        string renterEmail,
        int partySize,
        DateTimeOffset slotStartsAt,
        DateTimeOffset now)
    {
        if (slotId == Guid.Empty)
        {
            throw new ArgumentException("Slot is required.", nameof(slotId));
        }

        if (partySize is < 1 or > 6)
        {
            throw new ArgumentOutOfRangeException(nameof(partySize), "Party size must be between 1 and 6.");
        }

        if (!TryNormalizeEmail(renterEmail, out var normalizedEmail))
        {
            throw new ArgumentException("A valid renter email is required.", nameof(renterEmail));
        }

        if (now >= slotStartsAt)
        {
            throw new ArgumentException("A booking cannot be created at or after the slot start.", nameof(now));
        }

        var booking = new Booking(slotId, normalizedEmail, partySize, slotStartsAt.UtcDateTime);
        booking._history.Add(BookingHistory.Create(
            booking.Id,
            fromStatus: null,
            BookingStatus.Confirmed,
            now,
            actor: "renter",
            reason: "Booking created",
            sequence: 1));
        return booking;
    }

    public void TransitionTo(BookingStatus target, string actor, DateTimeOffset now, string reason)
    {
        var normalizedActor = actor?.Trim().ToLowerInvariant();
        if (normalizedActor is not ("owner" or "renter"))
        {
            throw new ArgumentException("Actor must be owner or renter.", nameof(actor));
        }

        if (target is not (BookingStatus.Cancelled or BookingStatus.Attended or BookingStatus.NoShow))
        {
            throw new ArgumentException("Target status is not a supported transition.", nameof(target));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("A transition reason is required.", nameof(reason));
        }

        if (Status != BookingStatus.Confirmed)
        {
            throw new InvalidOperationException("Only confirmed bookings can transition.");
        }

        if (target == BookingStatus.Cancelled && now >= SlotStartsAtUtc)
        {
            throw new InvalidOperationException("A booking can only be cancelled before the slot starts.");
        }

        if (target is BookingStatus.Attended or BookingStatus.NoShow
            && (normalizedActor != "owner" || now < SlotStartsAtUtc))
        {
            throw new InvalidOperationException("Only the owner can record attendance at or after the slot starts.");
        }

        _history.Add(BookingHistory.Create(
            Id,
            Status,
            target,
            now,
            normalizedActor,
            reason.Trim(),
            _history.Count + 1));
        Status = target;
    }

    private static bool TryNormalizeEmail(string email, out string normalizedEmail)
    {
        normalizedEmail = string.Empty;
        var candidate = email?.Trim();
        if (string.IsNullOrEmpty(candidate)
            || candidate.Any(char.IsWhiteSpace)
            || !MailAddress.TryCreate(candidate, out var parsed)
            || !string.Equals(parsed.Address, candidate, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        normalizedEmail = candidate.ToLowerInvariant();
        return true;
    }
}
