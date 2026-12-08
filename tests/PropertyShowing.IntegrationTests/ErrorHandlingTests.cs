using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PropertyShowing.Application.Persistence;
using PropertyShowing.Domain.Entities;
using Serilog.Core;
using Serilog.Events;
using System.Collections.Concurrent;

namespace PropertyShowing.IntegrationTests;

public sealed class ErrorHandlingTests
{
    [Fact]
    public async Task Client_errors_use_problem_details_for_400_404_and_409()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();

        using var invalid = await client.PostAsJsonAsync("/slots", new
        {
            propertyId = Guid.NewGuid(),
            startsAt = "2035-01-10T20:00:00",
            durationMinutes = 30,
            capacity = 3
        });
        using var missing = await client.GetAsync($"/bookings/{Guid.NewGuid()}/history");
        var slotId = await CreateSlotAsync(client, 1);
        using var created = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new { renterEmail = "a@example.com", partySize = 1 });
        using var conflict = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new { renterEmail = "a@example.com", partySize = 1 });

        await AssertProblemDetails(invalid, HttpStatusCode.BadRequest);
        await AssertProblemDetails(missing, HttpStatusCode.NotFound);
        await AssertProblemDetails(conflict, HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }

    [Fact]
    public async Task Unexpected_exceptions_return_generic_500_with_trace_id_only()
    {
        var sink = new CollectingSink();
        using var factory = new ApiTestFactory(sink, services =>
        {
            services.RemoveAll<ISlotRepository>();
            services.AddSingleton<ISlotRepository, ThrowingSlotRepository>();
        });
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/slots");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(500, body.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("private-secret-detail", body.RootElement.ToString());
        Assert.DoesNotContain("private-secret-detail", string.Join(" ", sink.Events.Select(x => x.RenderMessage())));
    }

    [Fact]
    public async Task Locked_database_returns_503_without_partial_booking_writes()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();
        var slotId = await CreateSlotAsync(client, 2);
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = factory.DatabasePath,
            Pooling = false,
            DefaultTimeout = 1
        }.ToString());
        await connection.OpenAsync();
        await using (var lockCommand = connection.CreateCommand())
        {
            lockCommand.CommandText = "BEGIN IMMEDIATE;";
            await lockCommand.ExecuteNonQueryAsync();
        }

        using var response = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new { renterEmail = "locked@example.com", partySize = 1 });
        await AssertProblemDetails(response, HttpStatusCode.ServiceUnavailable);
        await using (var rollback = connection.CreateCommand())
        {
            rollback.CommandText = "ROLLBACK;";
            await rollback.ExecuteNonQueryAsync();
        }

        using var scope = factory.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<PropertyShowing.Infrastructure.Persistence.BookingDbContext>();
        Assert.Equal(0, await database.ShowingSlots.Where(x => x.Id == slotId).Select(x => x.SeatsBooked).SingleAsync());
        Assert.Empty(await database.Bookings.ToListAsync());
    }

    [Fact]
    public async Task Request_logs_include_route_status_elapsed_trace_and_exclude_request_body()
    {
        var sink = new CollectingSink();
        using var factory = new ApiTestFactory(sink);
        using var client = factory.CreateClient();
        var email = "private-renter@example.com";
        var slotId = await CreateSlotAsync(client, 1);

        using var response = await client.PostAsJsonAsync($"/slots/{slotId}/bookings", new { renterEmail = email, partySize = 1 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var requestLog = Assert.Single(sink.Events, x =>
            x.MessageTemplate.Text.StartsWith("HTTP ", StringComparison.Ordinal)
            && x.Properties["RequestPath"].ToString().Contains("/bookings", StringComparison.Ordinal));
        Assert.Equal("POST", requestLog.Properties["RequestMethod"].ToString().Trim('"'));
        Assert.Equal("201", requestLog.Properties["StatusCode"].ToString());
        Assert.True(requestLog.Properties.ContainsKey("Elapsed"));
        Assert.True(requestLog.Properties.ContainsKey("TraceId"));
        var capturedLogs = string.Join(" ", sink.Events.Select(x =>
            x.RenderMessage() + " " + string.Join(" ", x.Properties.Values)));
        Assert.DoesNotContain(email, capturedLogs);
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

    private static async Task AssertProblemDetails(HttpResponseMessage response, HttpStatusCode statusCode)
    {
        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)statusCode, body.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("title").GetString()));
    }

    private sealed class CollectingSink : ILogEventSink
    {
        private readonly ConcurrentBag<LogEvent> _events = [];

        public IReadOnlyCollection<LogEvent> Events => _events.ToArray();

        public void Emit(LogEvent logEvent) => _events.Add(logEvent);
    }

    private sealed class ThrowingSlotRepository : ISlotRepository
    {
        public Task AddAsync(ShowingSlot slot, CancellationToken cancellationToken) =>
            Task.FromException(new InvalidOperationException("private-secret-detail"));

        public Task<IReadOnlyList<ShowingSlot>> ListAsync(
            Guid? propertyId,
            DateTimeOffset? from,
            DateTimeOffset? to,
            int page,
            int pageSize,
            CancellationToken cancellationToken) =>
            Task.FromException<IReadOnlyList<ShowingSlot>>(new InvalidOperationException("private-secret-detail"));
    }
}
