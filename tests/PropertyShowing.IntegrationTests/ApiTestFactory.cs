using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Data.Sqlite;
using PropertyShowing.Infrastructure.Persistence;
using PropertyShowing.Application.Persistence;
using PropertyShowing.Domain.Entities;
using Serilog.Core;

namespace PropertyShowing.IntegrationTests;

internal sealed class ApiTestFactory : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"property-api-{Guid.NewGuid():N}");
    private readonly MutableTimeProvider _timeProvider = new();
    public string DatabasePath => Path.Combine(_directory, "api-tests.db");
    private readonly WebApplicationFactory<Program> _factory;

    public ApiTestFactory(ILogEventSink? logSink = null, Action<IServiceCollection>? configureTestServices = null)
    {
        Directory.CreateDirectory(_directory);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<BookingDbContext>();
                services.RemoveAll<DbContextOptions<BookingDbContext>>();
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(_timeProvider);
                if (logSink is not null)
                {
                    services.AddSingleton<ILogEventSink>(logSink);
                }
                configureTestServices?.Invoke(services);
                services.AddDbContext<BookingDbContext>(options =>
                    options.UseSqlite(new SqliteConnectionStringBuilder
                    {
                        DataSource = DatabasePath,
                        ForeignKeys = true,
                        Pooling = false,
                        DefaultTimeout = 1
                    }.ToString()));
            }));
    }

    public HttpClient CreateClient() => _factory.CreateClient();

    public IServiceScope CreateScope() => _factory.Services.CreateScope();

    public void SetUtcNow(DateTimeOffset now) => _timeProvider.SetUtcNow(now);

    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private sealed class MutableTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void SetUtcNow(DateTimeOffset now) => _now = now.ToUniversalTime();
    }
}
