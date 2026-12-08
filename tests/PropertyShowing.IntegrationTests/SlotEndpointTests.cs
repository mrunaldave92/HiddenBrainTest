using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PropertyShowing.IntegrationTests;

public sealed class SlotEndpointTests
{
    [Fact]
    public async Task Create_slot_returns_created_with_normalized_utc_values()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var propertyId = Guid.NewGuid();
        var startsAt = DateTimeOffset.UtcNow.AddDays(2).ToString("O");

        using var response = await client.PostAsJsonAsync("/slots", new
        {
            propertyId,
            startsAt,
            durationMinutes = 30,
            capacity = 4
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(propertyId, body.RootElement.GetProperty("propertyId").GetGuid());
        Assert.Equal(0, body.RootElement.GetProperty("seatsBooked").GetInt32());
        Assert.Equal(4, body.RootElement.GetProperty("seatsRemaining").GetInt32());
        var returnedStart = DateTimeOffset.Parse(body.RootElement.GetProperty("startsAt").GetString()!);
        Assert.Equal(TimeSpan.Zero, returnedStart.Offset);
    }

    [Theory]
    [InlineData(14, 1)]
    [InlineData(121, 1)]
    [InlineData(30, 0)]
    [InlineData(30, 21)]
    public async Task Create_slot_rejects_invalid_bounds(int durationMinutes, int capacity)
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/slots", new
        {
            propertyId = Guid.NewGuid(),
            startsAt = DateTimeOffset.UtcNow.AddDays(1).ToString("O"),
            durationMinutes,
            capacity
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_slot_rejects_offsetless_time_and_list_normalizes_offsets_filters_orders_and_pages()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var propertyId = Guid.NewGuid();
        var otherPropertyId = Guid.NewGuid();

        using var offsetless = await client.PostAsJsonAsync("/slots", new
        {
            propertyId,
            startsAt = "2035-01-10T20:00:00",
            durationMinutes = 30,
            capacity = 3
        });
        Assert.Equal(HttpStatusCode.BadRequest, offsetless.StatusCode);

        await CreateSlot(client, otherPropertyId, "2035-01-10T18:00:00Z");
        await CreateSlot(client, propertyId, "2035-01-10T21:00:00+01:00");
        await CreateSlot(client, propertyId, "2035-01-10T15:00:00-05:00");
        await CreateSlot(client, propertyId, "2035-01-10T20:30:00Z");
        await CreateSlot(client, propertyId, "2035-01-10T22:00:00Z");

        using var response = await client.GetAsync(
            $"/slots?propertyId={propertyId}&from=2035-01-10T20:00:00Z&to=2035-01-10T22:00:00Z&page=1&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var slots = body.RootElement.EnumerateArray().ToArray();
        Assert.Equal(3, slots.Length);
        var starts = slots.Select(x => DateTimeOffset.Parse(x.GetProperty("startsAt").GetString()!)).ToArray();
        Assert.Equal(starts.Order().ToArray(), starts);
        Assert.Equal(starts[0], starts[1]);
        Assert.All(slots, x => Assert.Equal(3, x.GetProperty("seatsRemaining").GetInt32()));

        using var defaults = await client.GetAsync("/slots");
        using var defaultBody = JsonDocument.Parse(await defaults.Content.ReadAsStringAsync());
        Assert.Equal(5, defaultBody.RootElement.GetArrayLength());

        using var oversizedPage = await client.GetAsync("/slots?pageSize=101");
        using var unrepresentableOffset = await client.GetAsync("/slots?page=2147483647&pageSize=100");
        using var invalidRange = await client.GetAsync("/slots?from=2035-01-10T22:00:00Z&to=2035-01-10T20:00:00Z");
        Assert.Equal(HttpStatusCode.BadRequest, oversizedPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unrepresentableOffset.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRange.StatusCode);
    }

    [Fact]
    public async Task Create_slot_rejects_a_start_time_in_the_past()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/slots", new
        {
            propertyId = Guid.NewGuid(),
            startsAt = DateTimeOffset.UtcNow.AddMinutes(-1).ToString("O"),
            durationMinutes = 30,
            capacity = 3
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task CreateSlot(HttpClient client, Guid propertyId, string startsAt)
    {
        using var response = await client.PostAsJsonAsync("/slots", new
        {
            propertyId,
            startsAt,
            durationMinutes = 30,
            capacity = 3
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
