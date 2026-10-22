using Scalar.AspNetCore;
using ShoppingWeb.Ordering.API.OrderEndpoint;
using ShoppingWeb.Ordering.Application;
using ShoppingWeb.Ordering.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationService();

builder.AddNpgsqlDbContext<OrderDbContext>("postgres");

builder.Services.AddOpenApi();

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
