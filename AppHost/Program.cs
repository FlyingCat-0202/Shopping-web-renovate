var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres").WithPgAdmin();
var rabbitmq = builder.AddRabbitMQ("rabbitmq").WithManagementPlugin();
var redis = builder.AddRedis("redis");

var ProductApi = builder.AddProject<Projects.ShoppingWeb_Product_API>("product-api")
                      .WithReference(postgres)
                      .WithReference(rabbitmq)
                      .WithReference(redis);

var Cart = builder.AddProject<Projects.ShoppingWeb_Cart_API>("cart-api")
                  .WithReference(postgres)
                  .WithReference(rabbitmq)
                  .WithReference(redis);

var OrderApi = builder.AddProject<Projects.ShoppingWeb_Ordering_API>("order-api")
                      .WithReference(postgres)
                      .WithReference(rabbitmq)
                      .WithReference(redis)
                      .WithReference(Cart)
                      .WithReference(ProductApi);

var User = builder.AddProject<Projects.ShoppingWeb_Users_API>("user-api")
                  .WithReference(postgres)
                  .WithReference(rabbitmq)
                  .WithReference(redis);

builder.Build().Run();
