using Fraktura.Engine;
using Fraktura.Services;

namespace Fraktura.Configuration;

public static class ServiceConfiguration
{
    public static IServiceCollection AddFrakturaServices(this IServiceCollection services)
    {
        services.AddRazorComponents()
            .AddInteractiveServerComponents();

        services.AddHttpClient();

        services.AddSingleton<CatalogParser>();
        services.AddSingleton<CatalogService>();

        services.AddSingleton<AuthService>();
        services.AddSingleton<LobbyService>();
        services.AddScoped<PlayerSession>();

        return services;
    }
}