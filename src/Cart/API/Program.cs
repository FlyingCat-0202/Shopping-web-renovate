using MassTransit;
using Scalar.AspNetCore;
using SharedContracts;
using ShoppingWeb.Cart.API.Endpoint;
using ShoppingWeb.Cart.Application;
using ShoppingWeb.Cart.Application.Carts.Consumers;
using ShoppingWeb.Cart.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationService();

builder.AddNpgsqlDbContext<CartDbContext>("postgres");
builder.AddRedisDistributedCache("redis");

builder.Services.AddOpenApi();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderCompletedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        var connectionString = builder.Configuration.GetConnectionString("rabbitmq");

        cfg.Host(connectionString);

        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();

app.UseDefaultCors();

app.MapCartEndpoint();
app.MapDefaultHealthCheckEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.Run();
