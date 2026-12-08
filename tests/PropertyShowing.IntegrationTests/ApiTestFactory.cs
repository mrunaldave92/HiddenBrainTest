using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PropertyShowing.Infrastructure.Persistence;

namespace PropertyShowing.IntegrationTests;

internal sealed class ApiTestFactory : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"property-api-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _factory;

    public ApiTestFactory()
    {
        Directory.CreateDirectory(_directory);
        var databasePath = Path.Combine(_directory, "api-tests.db");
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<BookingDbContext>();
                services.RemoveAll<DbContextOptions<BookingDbContext>>();
                services.AddDbContext<BookingDbContext>(options =>
                    options.UseSqlite($"Data Source={databasePath};Foreign Keys=True;Pooling=False"));
            }));
    }

    public HttpClient CreateClient() => _factory.CreateClient();

    public IServiceScope CreateScope() => _factory.Services.CreateScope();

    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
