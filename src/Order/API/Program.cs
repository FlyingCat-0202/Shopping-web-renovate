using MassTransit;
using Scalar.AspNetCore;
using ShoppingWeb.Ordering.API.OrderEndpoint;
using ShoppingWeb.Ordering.Application;
using ShoppingWeb.Ordering.Application.Common.Clients;
using ShoppingWeb.Ordering.Application.Common.Interfaces;
using ShoppingWeb.Ordering.Application.Orders.Consumers;
using ShoppingWeb.Ordering.Application.Sagas;
using ShoppingWeb.Ordering.Domain;
using ShoppingWeb.Ordering.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationService();

builder.AddNpgsqlDbContext<OrderDbContext>("postgres");

builder.Services.AddHttpClient<ICartService, CartHttpClient>(client =>
{
    client.BaseAddress = new Uri("https+http://cart-api");
});

builder.Services.AddHttpClient<IProductService, ProductHttpClient>(client =>
{
    client.BaseAddress = new Uri("https+http://product-api");
});

builder.Services.AddOpenApi();

builder.Services.AddMassTransit(x =>
{
    x.AddDelayedMessageScheduler();

    x.AddConsumer<OrderCompletedConsumer>();
    x.AddConsumer<OrderCancelledConsumer>();
    x.AddConsumer<ProcessCardPaymentConsumer>();

    x.AddEntityFrameworkOutbox<OrderDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox();
    });

    x.AddSagaStateMachine<OrderStateMachine, OrderState>()
     .EntityFrameworkRepository(r =>
     {
         r.ExistingDbContext<OrderDbContext>();
         r.UsePostgres();
     });

    x.AddConfigureEndpointsCallback((context, name, cfg) =>
    {
        cfg.UseEntityFrameworkOutbox<OrderDbContext>(context);
    });

    x.UsingRabbitMq((context, cfg) =>
    {
        var connectionString = builder.Configuration.GetConnectionString("rabbitmq");

        cfg.Host(connectionString);
        cfg.UseDelayedMessageScheduler();
        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();

app.UseDefaultCors();

app.MapOrderEndpoint();
app.MapDefaultHealthCheckEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.Run();
