var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres").WithPgAdmin();
var productDb = postgres.AddDatabase("productdb");
var orderDb = postgres.AddDatabase("orderdb");
var cartDb = postgres.AddDatabase("cartdb");
var userDb = postgres.AddDatabase("userdb");
var rabbitmq = builder.AddRabbitMQ("rabbitmq").WithManagementPlugin();
var redis = builder.AddRedis("redis");

var jwtKey = builder.Configuration["Jwt:Key"] ?? "dev-only-super-secret-jwt-signing-key-at-least-32-bytes!";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "shoppingweb-user-api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "shoppingweb-services";

var ProductApi = builder.AddProject<Projects.ShoppingWeb_Product_API>("product-api")
                      .WithReference(productDb)
                      .WithReference(rabbitmq)
                      .WithReference(redis)
                      .WaitFor(productDb)
                      .WaitFor(rabbitmq)
                      .WaitFor(redis)
                      .WithEnvironment("Jwt__Key", jwtKey)
                      .WithEnvironment("Jwt__Issuer", jwtIssuer)
                      .WithEnvironment("Jwt__Audience", jwtAudience);

var Cart = builder.AddProject<Projects.ShoppingWeb_Cart_API>("cart-api")
                  .WithReference(cartDb)
                  .WithReference(rabbitmq)
                  .WithReference(redis)
                  .WaitFor(cartDb)
                  .WaitFor(rabbitmq)
                  .WaitFor(redis)
                  .WithEnvironment("Jwt__Key", jwtKey)
                  .WithEnvironment("Jwt__Issuer", jwtIssuer)
                  .WithEnvironment("Jwt__Audience", jwtAudience);

var OrderApi = builder.AddProject<Projects.ShoppingWeb_Ordering_API>("order-api")
                      .WithReference(orderDb)
                      .WithReference(rabbitmq)
                      .WithReference(redis)
                      .WithReference(Cart)
                      .WithReference(ProductApi)
                      .WaitFor(orderDb)
                      .WaitFor(rabbitmq)
                      .WaitFor(redis)
                      .WithEnvironment("Jwt__Key", jwtKey)
                      .WithEnvironment("Jwt__Issuer", jwtIssuer)
                      .WithEnvironment("Jwt__Audience", jwtAudience);

var User = builder.AddProject<Projects.ShoppingWeb_Users_API>("user-api")
                  .WithReference(userDb)
                  .WithReference(rabbitmq)
                  .WithReference(redis)
                  .WaitFor(userDb)
                  .WaitFor(redis)
                  .WithEnvironment("Jwt__Key", jwtKey)
                  .WithEnvironment("Jwt__Issuer", jwtIssuer)
                  .WithEnvironment("Jwt__Audience", jwtAudience);

builder.AddProject<Projects.ShoppingWeb_Gateway>("gateway")
       .WithExternalHttpEndpoints()
       .WithReference(ProductApi)
       .WithReference(OrderApi)
       .WithReference(Cart)
       .WithReference(User)
       .WithEnvironment("Jwt__Key", jwtKey)
       .WithEnvironment("Jwt__Issuer", jwtIssuer)
       .WithEnvironment("Jwt__Audience", jwtAudience);

builder.Build().Run();
