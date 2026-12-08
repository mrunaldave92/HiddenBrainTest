using Microsoft.Extensions.DependencyInjection;
using PropertyShowing.Application.Slots;
using PropertyShowing.Application.Bookings;
using PropertyShowing.Api.Errors;

namespace PropertyShowing.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<SlotService>();
        services.AddScoped<BookingService>();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();
        return services;
    }
}
