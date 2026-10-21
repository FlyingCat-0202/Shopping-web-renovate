using Microsoft.Extensions.DependencyInjection;
using ShoppingWeb.Users.Application.Common.Security;

namespace ShoppingWeb.Users.Application;

public static class ApplicationService
{
    public static IServiceCollection AddApplicationService(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(ApplicationService).Assembly);
        });

        // add password hasher
        services.AddSingleton<IPasswordHasher, AspNetIdentityPasswordHasher>();

        return services;
    }
}
