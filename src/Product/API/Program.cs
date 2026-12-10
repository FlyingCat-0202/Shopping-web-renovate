using API.Endpoint;
using MassTransit;
using Microsoft.EntityFrameworkCore;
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

app.UseExceptionHandler();
app.UseDefaultCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapProductEndpoint();
app.MapDefaultHealthCheckEndpoints();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
    await db.Database.MigrateAsync();

    if (!await db.Products.AnyAsync())
    {
        var categories = new[] { "Electronics", "Keyboards", "Mice", "Monitors", "Audio" }
            .Select(ShoppingWeb.Products.Domain.Category.Create)
            .ToArray();
        db.Categories.AddRange(categories);

        var products = Enumerable.Range(1, 1000).Select(i =>
            ShoppingWeb.Products.Domain.Product.CreateProduct(
                $"Sample Product {i:D4}",
                $"https://cdn.example.com/p/{i}.webp",
                $"Benchmark product #{i} in {categories[i % categories.Length].Name}",
                10m + (i % 50) * 5m,
                100_000,
                categories[i % categories.Length].Id));
        db.Products.AddRange(products);
        await db.SaveChangesAsync();
    }
    else
    {
        await db.Products
            .Where(p => p.Name.StartsWith("Sample Product ") && p.InStock < 100_000)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.InStock, 100_000));
    }

    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.Run();
