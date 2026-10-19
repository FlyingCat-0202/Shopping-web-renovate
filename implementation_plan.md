# Goal Description

Rebuild the `shopping-web` microservices project from scratch. The focus is on implementing essential core functionalities while maintaining a highly professional, enterprise-grade architecture.

## Architectural Structure (Design Patterns)

To make this system "as business as possible," we will combine **Clean Architecture** (for separation of concerns) with **Vertical Slice Architecture** (using CQRS and MediatR) inside the application layer.

Each Microservice (e.g., `Product.API`, `Ordering.API`) will follow this specific folder and project structure:

```text
src/Services/Product/
├── Product.API/                  # Presentation Layer 
│   ├── Program.cs                # Entry point, DI registrations
│   ├── Endpoints/                # Minimal API Endpoints (e.g., CreateProductEndpoint.cs)
│   └── Middlewares/              # Custom global exception handling
├── Product.Application/          # Application Layer (Business Use Cases)
│   ├── Features/                 # Vertical Slices organized by feature
│   │   ├── Products/
│   │   │   ├── Commands/         # Write operations (e.g., CreateProductCommand)
│   │   │   │   ├── CreateProductHandler.cs
│   │   │   │   └── CreateProductValidator.cs # FluentValidation rules
│   │   │   └── Queries/          # Read operations (e.g., GetProductsQuery)
│   │   │       └── GetProductsHandler.cs
│   ├── Behaviors/                # MediatR pipeline behaviors (Logging, Validation)
│   └── Data/                     # Interfaces for persistence (e.g., IApplicationDbContext)
├── Product.Domain/               # Domain Layer (Enterprise Logic)
│   ├── Entities/                 # Core business models (e.g., Product, Category)
│   ├── Exceptions/               # Domain-specific exceptions
│   └── ValueObjects/             # Immutable data types (DDD approach)
└── Product.Infrastructure/       # Infrastructure Layer (External Concerns)
    ├── Database/                 # EF Core DbContext, Migrations
    └── Interceptors/             # EF Core Interceptors (e.g., Auditable entities)
```

## Roadmap & Features to Code

Here is the step-by-step breakdown of exactly what we will code and the features required for each phase.

### Phase 1: Infrastructure & Orchestration (The Plumbing)
*This sets up the developer environment and cross-cutting concerns.*
* **AppHost (Aspire):** Code the orchestration logic to spin up PostgreSQL, Redis, and RabbitMQ containers automatically.
* **ServiceDefaults:** Code standard configurations for OpenTelemetry (distributed tracing, metrics), Serilog (structured logging), and Health Checks. This ensures every service we build next is instantly observable.

### Phase 2: Catalog/Product Microservice
*Goal: Manage the store inventory. Read-heavy.*
* **Domain:** Define `Product` entity (Id, Name, Description, Price, StockQuantity).
* **Infrastructure:** Implement `ProductDbContext` using Entity Framework Core connected to PostgreSQL.
* **Application (Features to Code):**
  * `CreateProduct` (Command)
  * `UpdateProduct` (Command)
  * `DeleteProduct` (Command)
  * `GetProducts` (Query - We will code this with Redis caching for speed)
  * `GetProductById` (Query)
* **Endpoints:** Expose Minimal APIs using the Carter library (or standard ASP.NET Core minimal APIs) for the above features.

### Phase 3: Basket/Cart Microservice
*Goal: Temporary storage for user carts. Write-heavy.*
* **Architecture Shift:** We don't need a heavy relational database here. We will code this to use **Redis** directly as our primary data store.
* **Domain/Models:** `ShoppingCart` (UserId, List of `ShoppingCartItem`), `ShoppingCartItem` (ProductId, ProductName, Price, Quantity).
* **Application (Features to Code):**
  * `GetBasket` (Query - Fetch from Redis)
  * `StoreBasket` (Command - Save/Update to Redis)
  * `DeleteBasket` (Command - Clear cart)
  * `CheckoutBasket` (Command - The crucial transition step. Validates cart and publishes an event).

### Phase 4: Event-Driven Communication (RabbitMQ)
*Goal: Asynchronous messaging between services.*
* **BuildingBlocks.Messaging:** Create a shared class library for defining integration events.
  * Code `BasketCheckoutEvent` (UserId, TotalPrice, Items).
* **MassTransit Setup:** Code the RabbitMQ publisher in the Basket service.

### Phase 5: Ordering Microservice
*Goal: Process and persist final orders. Transactional.*
* **Domain:** `Order` entity (Id, UserId, OrderDate, TotalPrice, Status), `OrderItem` entity. Use Domain-Driven Design (DDD) concepts like Aggregates.
* **Infrastructure:** Implement `OrderDbContext` (PostgreSQL).
* **Application (Features to Code):**
  * **Event Consumer:** Code an `IConsumer<BasketCheckoutEvent>` to listen to the message bus. When received, it automatically triggers order creation.
  * `GetOrdersByUser` (Query)
* **Amazing Feature (Outbox Pattern):** If we need to notify other services (like an Email service), we will code the EF Core Outbox pattern to guarantee event delivery even if the database or RabbitMQ crashes.

### Phase 6: API Gateway
*Goal: Single entry point for frontend clients.*
* **YARP Gateway:** Code the `appsettings.json` and Program.cs routing configuration to securely route `/products` to the Catalog service and `/basket` to the Basket service.

## Open Questions

> [!IMPORTANT]
> How would you like to proceed? 

1. **Does this Project Structure (Clean Architecture + CQRS) meet your expectations for a "business-level" standard?**
2. **Are there any specific features missing from the microservices (e.g., Discount service, Payment service) that you want included?**
3. **If this looks good, we can begin Phase 1 (AppHost & ServiceDefaults) immediately. Shall we begin?**
