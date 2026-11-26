using Microsoft.Extensions.DependencyInjection;

using StudyPortal.Application.Routing;

namespace StudyPortal.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<PageResolver>();
        return services;
    }
}