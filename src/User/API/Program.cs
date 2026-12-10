using Microsoft.EntityFrameworkCore;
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

app.UseExceptionHandler();
app.UseDefaultCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapUserEndpoint();
app.MapDefaultHealthCheckEndpoints();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<UserDbContext>();
    await db.Database.MigrateAsync();

    if (!await db.Users.AnyAsync())
    {
        var hasher = scope.ServiceProvider.GetRequiredService<ShoppingWeb.Users.Application.Common.Security.IPasswordHasher>();
        db.Users.AddRange(
            ShoppingWeb.Users.Domain.User.Create("admin", hasher.HashPassword("Admin123!"), "admin@shop.com", role: ShoppingWeb.Users.Domain.UserRoles.Admin),
            ShoppingWeb.Users.Domain.User.Create("customer", hasher.HashPassword("Customer123!"), "customer@shop.com", role: ShoppingWeb.Users.Domain.UserRoles.Customer));
        await db.SaveChangesAsync();
    }

    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.Run();
