using Microsoft.Extensions.DependencyInjection;

namespace ShoppingWeb.Ordering.Application;

public static class ApplicationService
{
    public static IServiceCollection AddApplicationService(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(ApplicationService).Assembly);
        });

        return services;
    }
}
