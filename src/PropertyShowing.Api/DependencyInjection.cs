using Microsoft.Extensions.DependencyInjection;
using PropertyShowing.Application.Slots;

namespace PropertyShowing.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<SlotService>();
        return services;
    }
}
