using Gaku.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Gaku.Application.Extensions;

/// <summary>Registers the Application layer in the dependency injection container.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ITrailService"/> and <see cref="IMapService"/> as scoped services.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ITrailService, TrailService>();
        services.AddScoped<IMapService, MapService>();
        return services;
    }
}
