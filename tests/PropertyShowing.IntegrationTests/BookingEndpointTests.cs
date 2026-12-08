using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PropertyShowing.Infrastructure.Persistence;

namespace PropertyShowing.IntegrationTests;

public sealed class BookingEndpointTests
{
    [Fact]
    public async Task Create_booking_reserves_seats_and_records_confirmed_state()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var slotId = await CreateSlotAsync(client, capacity: 3);

        using var response = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new
        {
            renterEmail = " Renter@Example.com ",
            partySize = 2
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Confirmed", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(2, body.RootElement.GetProperty("partySize").GetInt32());
        using var scope = factory.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
        Assert.Equal(2, await database.ShowingSlots.Where(x => x.Id == slotId).Select(x => x.SeatsBooked).SingleAsync());
        Assert.Single(await database.BookingHistories.ToListAsync());
    }

    [Theory]
    [InlineData("not-an-email", 1)]
    [InlineData("renter@example.com", 0)]
    [InlineData("renter@example.com", 7)]
    public async Task Create_booking_rejects_invalid_email_or_party_size(string renterEmail, int partySize)
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var slotId = await CreateSlotAsync(client, capacity: 5);

        using var response = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new { renterEmail, partySize });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Missing_full_and_duplicate_bookings_return_expected_codes()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var slotId = await CreateSlotAsync(client, capacity: 1);

        using var missing = await client.PostAsJsonAsync($"/slots/{Guid.NewGuid()}/bookings", new { renterEmail = "a@example.com", partySize = 1 });
        using var created = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new { renterEmail = "a@example.com", partySize = 1 });
        using var duplicate = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new { renterEmail = "A@example.com", partySize = 1 });
        using var full = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new { renterEmail = "b@example.com", partySize = 1 });

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, full.StatusCode);
    }

    [Fact]
    public async Task Concurrent_bookings_never_exceed_slot_capacity()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var slotId = await CreateSlotAsync(client, capacity: 4);

        var requests = Enumerable.Range(0, 10).Select(async index =>
        {
            using var response = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new
            {
                renterEmail = $"renter{index}@example.com",
                partySize = 1
            });
            return response.StatusCode;
        });
        var results = await Task.WhenAll(requests);

        Assert.Equal(4, results.Count(x => x == HttpStatusCode.Created));
        Assert.Equal(6, results.Count(x => x == HttpStatusCode.Conflict));
        Assert.DoesNotContain(results, x => x == HttpStatusCode.InternalServerError || x == HttpStatusCode.ServiceUnavailable);
        using var scope = factory.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
        Assert.Equal(4, await database.ShowingSlots.Where(x => x.Id == slotId).Select(x => x.SeatsBooked).SingleAsync());
        Assert.Equal(4, await database.Bookings.CountAsync());
    }

    private static async Task<Guid> CreateSlotAsync(HttpClient client, int capacity)
    {
        using var response = await client.PostAsJsonAsync("/slots", new
        {
            propertyId = Guid.NewGuid(),
            startsAt = DateTimeOffset.UtcNow.AddDays(2).ToString("O"),
            durationMinutes = 30,
            capacity
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("id").GetGuid();
    }
}
