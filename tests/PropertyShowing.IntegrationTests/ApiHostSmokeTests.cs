using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using PropertyShowing.Infrastructure.Persistence;

namespace PropertyShowing.IntegrationTests;

public sealed class ApiHostSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiHostSmokeTests(WebApplicationFactory<Program> factory) => _factory = factory;

    [Fact]
    public async Task Api_host_starts_and_unknown_route_returns_not_found()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/__module1_smoke");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Api_host_applies_database_migrations_on_startup()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/__startup_migration_check");
        using var scope = _factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEmpty(await database.Database.GetAppliedMigrationsAsync());
    }
}
