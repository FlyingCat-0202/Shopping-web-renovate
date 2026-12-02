using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SharedContracts;

namespace ShoppingWeb.Ordering.Application;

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

        return services;
    }
}
