using MassTransit;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using ShoppingWeb.Cart.API.Endpoint;
using ShoppingWeb.Cart.Application;
using ShoppingWeb.Cart.Application.Carts.Consumers;
using ShoppingWeb.Cart.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationService();

builder.AddNpgsqlDbContext<CartDbContext>("cartdb");
builder.AddRedisDistributedCache("redis");

builder.Services.AddOpenApi();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderCompletedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        var connectionString = builder.Configuration.GetConnectionString("rabbitmq");

        cfg.Host(connectionString);
        cfg.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(2)));
        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseDefaultCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapCartEndpoint();
app.MapDefaultHealthCheckEndpoints();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CartDbContext>();
    await db.Database.MigrateAsync();
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.Run();
