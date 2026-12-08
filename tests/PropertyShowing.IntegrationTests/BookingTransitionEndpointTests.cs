using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace PropertyShowing.IntegrationTests;

public sealed class BookingTransitionEndpointTests
{
    [Theory]
    [InlineData("renter")]
    [InlineData("owner")]
    public async Task Cancellation_before_start_releases_seats_once_and_appends_history(string actor)
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var (slotId, bookingId, startsAt) = await CreateBookingAsync(client, capacity: 2);
        factory.SetUtcNow(startsAt.AddMinutes(-1));

        using var cancelled = await TransitionAsync(client, bookingId, "Cancelled", actor, "Schedule changed");
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        using var repeated = await TransitionAsync(client, bookingId, "Cancelled", actor, "Repeat");
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);

        using var historyResponse = await client.GetAsync($"/bookings/{bookingId}/history");
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        using var body = JsonDocument.Parse(await historyResponse.Content.ReadAsStringAsync());
        var history = body.RootElement.EnumerateArray().ToArray();
        Assert.Equal(2, history.Length);
        Assert.Equal("Confirmed", history[0].GetProperty("toStatus").GetString());
        Assert.Equal("Cancelled", history[1].GetProperty("toStatus").GetString());
        Assert.Equal("Confirmed", history[1].GetProperty("fromStatus").GetString());
        Assert.Equal(actor, history[1].GetProperty("actor").GetString());
        Assert.Equal("Schedule changed", history[1].GetProperty("reason").GetString());
        Assert.Equal(2, history[1].GetProperty("sequence").GetInt32());
        Assert.Equal(TimeSpan.Zero, DateTimeOffset.Parse(history[1].GetProperty("occurredAtUtc").GetString()!).Offset);

        using var scope = factory.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<PropertyShowing.Infrastructure.Persistence.BookingDbContext>();
        Assert.Equal(0, await database.ShowingSlots.Where(x => x.Id == slotId).Select(x => x.SeatsBooked).SingleAsync());
    }

    [Fact]
    public async Task Cancellation_at_start_is_rejected_without_releasing_seats()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var (slotId, bookingId, startsAt) = await CreateBookingAsync(client, capacity: 2);
        factory.SetUtcNow(startsAt);

        using var response = await TransitionAsync(client, bookingId, "Cancelled", "renter", "Too late");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var scope = factory.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<PropertyShowing.Infrastructure.Persistence.BookingDbContext>();
        Assert.Equal(1, await database.ShowingSlots.Where(x => x.Id == slotId).Select(x => x.SeatsBooked).SingleAsync());
    }

    [Theory]
    [InlineData("Attended", 0)]
    [InlineData("NoShow", 3600)]
    public async Task Owner_can_record_attendance_at_or_after_start(string targetStatus, int secondsAfterStart)
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var (_, bookingId, startsAt) = await CreateBookingAsync(client, capacity: 2);
        factory.SetUtcNow(startsAt.AddSeconds(secondsAfterStart));

        using var response = await TransitionAsync(client, bookingId, targetStatus, "owner", "Showing outcome");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var repeated = await TransitionAsync(client, bookingId, targetStatus == "Attended" ? "NoShow" : "Cancelled", "owner", "Change outcome");
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
    }

    [Theory]
    [InlineData("renter", "Attended", 0)]
    [InlineData("owner", "NoShow", -1)]
    public async Task Disallowed_actor_or_time_returns_conflict(string actor, string targetStatus, int secondsRelativeToStart)
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var (_, bookingId, startsAt) = await CreateBookingAsync(client, capacity: 2);
        factory.SetUtcNow(startsAt.AddSeconds(secondsRelativeToStart));

        using var response = await TransitionAsync(client, bookingId, targetStatus, actor, "Invalid attempt");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_actor_is_bad_request_and_missing_history_is_not_found()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var (_, bookingId, _) = await CreateBookingAsync(client, capacity: 2);

        using var invalidActor = await TransitionAsync(client, bookingId, "Cancelled", "visitor", "Reason");
        using var numericTarget = await TransitionAsync(client, bookingId, "1", "renter", "Reason");
        using var missing = await client.GetAsync($"/bookings/{Guid.NewGuid()}/history");

        Assert.Equal(HttpStatusCode.BadRequest, invalidActor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, numericTarget.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Failed_transition_history_write_rolls_back_seat_release_and_booking_status()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var (slotId, bookingId, startsAt) = await CreateBookingAsync(client, capacity: 2);
        factory.SetUtcNow(startsAt.AddMinutes(-1));
        using var scope = factory.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<PropertyShowing.Infrastructure.Persistence.BookingDbContext>();
        await database.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER RejectCancellationHistory BEFORE INSERT ON BookingHistories WHEN NEW.ToStatus = 1 BEGIN SELECT RAISE(ABORT, 'history write rejected'); END;");

        using var response = await TransitionAsync(client, bookingId, "Cancelled", "renter", "Schedule changed");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(1, await database.ShowingSlots.Where(x => x.Id == slotId).Select(x => x.SeatsBooked).SingleAsync());
        Assert.Equal("Confirmed", (await database.Bookings.SingleAsync(x => x.Id == bookingId)).Status.ToString());
        Assert.Single(await database.BookingHistories.Where(x => x.BookingId == bookingId).ToListAsync());
    }

    private static async Task<(Guid SlotId, Guid BookingId, DateTimeOffset StartsAt)> CreateBookingAsync(HttpClient client, int capacity)
    {
        var startsAt = DateTimeOffset.UtcNow.AddMinutes(30);
        using var slotResponse = await client.PostAsJsonAsync("/slots", new
        {
            propertyId = Guid.NewGuid(),
            startsAt = startsAt.ToString("O"),
            durationMinutes = 30,
            capacity
        });
        Assert.Equal(HttpStatusCode.Created, slotResponse.StatusCode);
        using var slotBody = JsonDocument.Parse(await slotResponse.Content.ReadAsStringAsync());
        var slotId = slotBody.RootElement.GetProperty("id").GetGuid();

        using var bookingResponse = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new
        {
            renterEmail = "renter@example.com",
            partySize = 1
        });
        Assert.Equal(HttpStatusCode.Created, bookingResponse.StatusCode);
        using var bookingBody = JsonDocument.Parse(await bookingResponse.Content.ReadAsStringAsync());
        return (slotId, bookingBody.RootElement.GetProperty("id").GetGuid(), startsAt);
    }

    private static Task<HttpResponseMessage> TransitionAsync(
        HttpClient client,
        Guid bookingId,
        string targetStatus,
        string actor,
        string reason) =>
        client.PostAsJsonAsync($"/bookings/{bookingId}/transitions", new { targetStatus, actor, reason });
}
