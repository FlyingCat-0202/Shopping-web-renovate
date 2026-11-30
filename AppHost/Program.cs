var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres").WithPgAdmin();
var productDb = postgres.AddDatabase("productdb");
var orderDb = postgres.AddDatabase("orderdb");
var cartDb = postgres.AddDatabase("cartdb");
var userDb = postgres.AddDatabase("userdb");
var rabbitmq = builder.AddRabbitMQ("rabbitmq").WithManagementPlugin();
var redis = builder.AddRedis("redis");

var ProductApi = builder.AddProject<Projects.ShoppingWeb_Product_API>("product-api")
                      .WithReference(productDb)
                      .WithReference(rabbitmq)
                      .WithReference(redis);

var Cart = builder.AddProject<Projects.ShoppingWeb_Cart_API>("cart-api")
                  .WithReference(cartDb)
                  .WithReference(rabbitmq)
                  .WithReference(redis);

var OrderApi = builder.AddProject<Projects.ShoppingWeb_Ordering_API>("order-api")
                      .WithReference(orderDb)
                      .WithReference(rabbitmq)
                      .WithReference(redis)
                      .WithReference(Cart)
                      .WithReference(ProductApi);

var User = builder.AddProject<Projects.ShoppingWeb_Users_API>("user-api")
                  .WithReference(userDb)
                  .WithReference(rabbitmq)
                  .WithReference(redis);

builder.AddProject<Projects.ShoppingWeb_Gateway>("gateway")
       .WithExternalHttpEndpoints()
       .WithReference(ProductApi)
       .WithReference(OrderApi)
       .WithReference(Cart)
       .WithReference(User);

builder.Build().Run();
