using API.Endpoint;
using Scalar.AspNetCore;
using ShoppingWeb.Products.Application;
using ShoppingWeb.Products.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationServices();

builder.AddNpgsqlDbContext<ProductDbContext>("postgres");
builder.AddRedisDistributedCache("redis");

builder.Services.AddOpenApi();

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
