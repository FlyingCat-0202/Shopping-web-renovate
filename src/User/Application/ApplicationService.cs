using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SharedContracts;
using ShoppingWeb.Users.Application.Common.Security;

namespace ShoppingWeb.Users.Application;

public static class ApplicationService
{
    public static IServiceCollection AddApplicationService(this IServiceCollection services)
    {
        var assembly = typeof(ApplicationService).Assembly;

        services.AddValidatorsFromAssembly(assembly);
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddSingleton<IPasswordHasher, AspNetIdentityPasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

        return services;
    }
}
