using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PropertyShowing.Application.Persistence;
using PropertyShowing.Infrastructure.Persistence;
using PropertyShowing.Infrastructure.Repositories;

namespace PropertyShowing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true,
            DefaultTimeout = 2
        }.ToString();

        services.AddDbContext<BookingDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<ISlotRepository, SlotRepository>();
        return services;
    }
}
