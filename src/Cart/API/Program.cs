using Scalar.AspNetCore;
using ShoppingWeb.Cart.API.Endpoint;
using ShoppingWeb.Cart.Application;
using ShoppingWeb.Cart.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationService();

builder.AddNpgsqlDbContext<CartDbContext>("postgres");
builder.AddRedisDistributedCache("redis");

builder.Services.AddOpenApi();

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
