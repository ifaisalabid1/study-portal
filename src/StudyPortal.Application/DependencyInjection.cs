using Microsoft.Extensions.DependencyInjection;

using StudyPortal.Application.Routing;
using StudyPortal.Application.Seo;

namespace StudyPortal.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<PageResolver>();
        services.AddScoped<SitemapService>();
        return services;
    }
}