using Scalar.AspNetCore;
using ShoppingWeb.Users.API.Endpoint;
using ShoppingWeb.Users.Application;
using ShoppingWeb.Users.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationService();

builder.AddNpgsqlDbContext<UserDbContext>("userdb");
builder.AddRedisDistributedCache("redis");

builder.Services.AddOpenApi();

var app = builder.Build();

app.UseDefaultCors();

app.MapUserEndpoint();
app.MapDefaultHealthCheckEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.Run();
