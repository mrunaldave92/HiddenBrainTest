using PropertyShowing.Domain.Entities;
using PropertyShowing.Domain.Enums;

namespace PropertyShowing.UnitTests;

public sealed class ShowingSlotTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_normalizes_start_to_utc_and_initializes_available_seats()
    {
        var startsAt = Now.AddHours(8).ToOffset(TimeSpan.FromHours(5.5));

        var slot = ShowingSlot.Create(Guid.NewGuid(), startsAt, 30, 8, Now);

        Assert.Equal(startsAt.UtcDateTime, slot.StartsAtUtc);
        Assert.Equal(8, slot.SeatsRemaining);
        Assert.Equal(0, slot.SeatsBooked);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(120)]
    public void Create_accepts_duration_boundaries(int durationMinutes)
    {
        var slot = ShowingSlot.Create(Guid.NewGuid(), Now.AddHours(1), durationMinutes, 8, Now);

        Assert.Equal(durationMinutes, slot.DurationMinutes);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public void Create_accepts_capacity_boundaries(int capacity)
    {
        var slot = ShowingSlot.Create(Guid.NewGuid(), Now.AddHours(1), 30, capacity, Now);

        Assert.Equal(capacity, slot.SeatsRemaining);
    }
    [Theory]
    [InlineData(14)]
    [InlineData(121)]
    public void Create_rejects_duration_outside_allowed_range(int durationMinutes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ShowingSlot.Create(Guid.NewGuid(), Now.AddHours(1), durationMinutes, 8, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public void Create_rejects_capacity_outside_allowed_range(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ShowingSlot.Create(Guid.NewGuid(), Now.AddHours(1), 30, capacity, Now));
    }

    [Fact]
    public void Create_rejects_missing_property()
    {
        Assert.Throws<ArgumentException>(() =>
            ShowingSlot.Create(Guid.Empty, Now.AddHours(1), 30, 8, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_rejects_start_that_is_not_in_the_future(int secondsFromNow)
    {
        Assert.Throws<ArgumentException>(() =>
            ShowingSlot.Create(Guid.NewGuid(), Now.AddSeconds(secondsFromNow), 30, 8, Now));
    }

    [Fact]
    public void ReserveSeats_rejects_a_booking_that_would_exceed_capacity()
    {
        var slot = ShowingSlot.Create(Guid.NewGuid(), Now.AddHours(1), 30, 3, Now);

        slot.ReserveSeats(2);

        Assert.Equal(1, slot.SeatsRemaining);
        Assert.Throws<InvalidOperationException>(() => slot.ReserveSeats(2));
        Assert.Equal(2, slot.SeatsBooked);
    }
}

public sealed class BookingTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset StartsAt = Now.AddHours(1);
    private static readonly Guid SlotId = Guid.NewGuid();

    [Fact]
    public void Create_normalizes_email_and_records_initial_confirmed_history()
    {
        var booking = Booking.Create(SlotId, "  Renter@Example.COM ", 2, StartsAt, Now);

        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal("renter@example.com", booking.RenterEmailNormalized);
        var history = Assert.Single(booking.History);
        Assert.Null(history.FromStatus);
        Assert.Equal(BookingStatus.Confirmed, history.ToStatus);
        Assert.Equal("renter", history.Actor);
        Assert.Equal(1, history.Sequence);
        Assert.Equal(Now.UtcDateTime, history.OccurredAtUtc);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void Create_accepts_party_size_boundaries(int partySize)
    {
        var booking = Booking.Create(SlotId, "renter@example.com", partySize, StartsAt, Now);

        Assert.Equal(partySize, booking.PartySize);
    }
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Create_rejects_party_size_outside_allowed_range(int partySize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Booking.Create(SlotId, "renter@example.com", partySize, StartsAt, Now));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("name <renter@example.com>")]
    public void Create_rejects_invalid_renter_email(string email)
    {
        Assert.Throws<ArgumentException>(() => Booking.Create(SlotId, email, 1, StartsAt, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Create_rejects_booking_at_or_after_slot_start(int secondsAfterStart)
    {
        Assert.Throws<ArgumentException>(() =>
            Booking.Create(SlotId, "renter@example.com", 1, StartsAt, StartsAt.AddSeconds(secondsAfterStart)));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("renter")]
    public void TransitionTo_allows_cancellation_before_slot_start_and_records_history(string actor)
    {
        var booking = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);
        var cancelledAt = StartsAt.AddTicks(-1);

        booking.TransitionTo(BookingStatus.Cancelled, actor, cancelledAt, "Schedule changed");

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Collection(booking.History,
            created => Assert.Equal(BookingStatus.Confirmed, created.ToStatus),
            cancelled =>
            {
                Assert.Equal(BookingStatus.Confirmed, cancelled.FromStatus);
                Assert.Equal(BookingStatus.Cancelled, cancelled.ToStatus);
                Assert.Equal(actor, cancelled.Actor);
                Assert.Equal(2, cancelled.Sequence);
                Assert.Equal(cancelledAt.UtcDateTime, cancelled.OccurredAtUtc);
            });
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("renter")]
    public void TransitionTo_rejects_cancellation_at_or_after_slot_start(string actor)
    {
        foreach (var time in new[] { StartsAt, StartsAt.AddTicks(1) })
        {
            var booking = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);
            Assert.Throws<InvalidOperationException>(() =>
                booking.TransitionTo(BookingStatus.Cancelled, actor, time, "Schedule changed"));
            Assert.Equal(BookingStatus.Confirmed, booking.Status);
            Assert.Single(booking.History);
        }
    }

    [Theory]
    [InlineData(BookingStatus.Attended)]
    [InlineData(BookingStatus.NoShow)]
    public void TransitionTo_allows_owner_to_record_attendance_at_slot_start(BookingStatus target)
    {
        var booking = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);

        booking.TransitionTo(target, "owner", StartsAt, "Showing outcome");

        Assert.Equal(target, booking.Status);
        Assert.Equal(2, booking.History.Count);
    }

    [Theory]
    [InlineData(BookingStatus.Attended)]
    [InlineData(BookingStatus.NoShow)]
    public void TransitionTo_allows_owner_to_record_attendance_after_slot_start(BookingStatus target)
    {
        var booking = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);

        booking.TransitionTo(target, "owner", StartsAt.AddTicks(1), "Showing outcome");

        Assert.Equal(target, booking.Status);
    }
    [Theory]
    [InlineData(BookingStatus.Attended)]
    [InlineData(BookingStatus.NoShow)]
    public void TransitionTo_rejects_renter_attendance_and_owner_attendance_before_start(BookingStatus target)
    {
        var renterAttempt = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);
        Assert.Throws<InvalidOperationException>(() =>
            renterAttempt.TransitionTo(target, "renter", StartsAt, "Showing outcome"));

        var earlyOwnerAttempt = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);
        Assert.Throws<InvalidOperationException>(() =>
            earlyOwnerAttempt.TransitionTo(target, "owner", StartsAt.AddTicks(-1), "Showing outcome"));
    }

    [Fact]
    public void TransitionTo_rejects_unknown_actor_or_target_status()
    {
        var invalidActorBooking = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);
        Assert.Throws<ArgumentException>(() =>
            invalidActorBooking.TransitionTo(BookingStatus.Cancelled, "admin", Now, "Reason"));

        var invalidTargetBooking = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);
        Assert.Throws<ArgumentException>(() =>
            invalidTargetBooking.TransitionTo(BookingStatus.Confirmed, "renter", Now, "Reason"));
    }

    [Theory]
    [InlineData(BookingStatus.Cancelled, "owner", BookingStatus.Attended)]
    [InlineData(BookingStatus.Attended, "owner", BookingStatus.Cancelled)]
    [InlineData(BookingStatus.NoShow, "owner", BookingStatus.Cancelled)]
    public void TransitionTo_rejects_transitions_from_terminal_states(BookingStatus first, string actor, BookingStatus next)
    {
        var booking = Booking.Create(SlotId, "renter@example.com", 1, StartsAt, Now);
        var firstAt = first == BookingStatus.Cancelled ? StartsAt.AddTicks(-1) : StartsAt;
        booking.TransitionTo(first, actor, firstAt, "First outcome");
        var historyCount = booking.History.Count;

        Assert.Throws<InvalidOperationException>(() =>
            booking.TransitionTo(next, actor, StartsAt, "Second outcome"));
        Assert.Equal(first, booking.Status);
        Assert.Equal(historyCount, booking.History.Count);
    }
}
