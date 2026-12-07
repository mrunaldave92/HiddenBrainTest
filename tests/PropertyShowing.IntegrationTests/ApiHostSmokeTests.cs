using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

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
}
