using Microsoft.Extensions.DependencyInjection;
using VisitorManagement.Application.Interfaces.Services;
using VisitorManagement.Application.Services;

namespace VisitorManagement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IVisitorService, VisitorService>();
        services.AddScoped<IHostService, HostService>();
        services.AddScoped<IPurposeService, PurposeService>();
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();
        return services;
    }
}
