using API.Endpoint;
using MassTransit;
using Scalar.AspNetCore;
using ShoppingWeb.Product.Application.Products.Consumers;
using ShoppingWeb.Products.Application;
using ShoppingWeb.Products.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationServices();

builder.AddNpgsqlDbContext<ProductDbContext>("productdb");
builder.AddRedisDistributedCache("redis");

builder.Services.AddOpenApi();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderCreatedConsumer>();
    x.AddConsumer<RestoreStockConsumer>();

    x.AddEntityFrameworkOutbox<ProductDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox();
    });

    x.AddConfigureEndpointsCallback((context, name, cfg) =>
    {
        cfg.UseEntityFrameworkOutbox<ProductDbContext>(context);
    });

    x.UsingRabbitMq((context, cfg) =>
    {
        var connectionString = builder.Configuration.GetConnectionString("rabbitmq");
        cfg.Host(connectionString);
        cfg.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(2)));
        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();

app.UseDefaultCors();

app.MapProductEndpoint();
app.MapDefaultHealthCheckEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // Interactive API Docs at /scalar/v1
}

app.UseHttpsRedirection();

app.Run();
