namespace ShoppingWeb.Products.Application;

using Microsoft.Extensions.DependencyInjection;

public static class ApplicationService
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddMediatR(cfg => 
            cfg.RegisterServicesFromAssembly(typeof(ApplicationService).Assembly));

        return services;
    }
}
