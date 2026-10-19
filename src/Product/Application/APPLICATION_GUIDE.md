# Product Application Layer Guide & Method Explanation

This document explains the architecture, CQRS design, Redis distributed caching, and the purpose and internal workings of **every method** in the `Application` layer of the Product microservice.

---

## 1. Architectural Overview (CQRS Pattern)

The Application layer implements the **Command Query Responsibility Segregation (CQRS)** pattern using **MediatR**:
* **Commands (Writes):** Modify state (`Create`, `Update`, `Delete`). They mutate data in PostgreSQL and **invalidate** Redis caches.
* **Queries (Reads):** Fetch data (`GetProducts`, `GetProductById`). They utilize the **Cache-Aside Pattern** with Redis for ultra-low latency and reduced database load.

```mermaid
flowchart TD
    subgraph Client / API
        REQ[Incoming HTTP Request]
    end

    subgraph MediatR Bus
        M[ISender / IMediator]
    end

    subgraph Commands [Write Operations]
        C1[CreateProductHandler]
        C2[UpdateProductHandler]
        C3[DeleteProductHandler]
    end

    subgraph Queries [Read Operations]
        Q1[GetProductsHandler]
        Q2[GetProductByIdHandler]
    end

    subgraph Storage
        PG[(PostgreSQL Database)]
        RD[(Redis Distributed Cache)]
    end

    REQ --> M
    M -->|Command| Commands
    M -->|Query| Queries

    Commands -->|Write Data| PG
    Commands -->|Invalidate Cache| RD

    Queries -->|1. Check Cache| RD
    Queries -->|2. Cache Miss: Query DB| PG
    Queries -->|3. Write Back Cache| RD
```

---

## 2. Domain Methods (`Domain.Product`)

Located in [`Product.cs`](file:///d:/Project/Shopping%20web/src/Product/Domain/Product.cs).

### `ValidateProduct(string _name, decimal _price, int _instock)`
* **Purpose:** Ensures business rules are satisfied before creating or updating a product.
* **Logic:** 
  - Verifies `Name` is neither `null` nor empty.
  - Verifies `Price >= 0` (cannot be negative).
  - Verifies `InStock >= 0` (inventory count cannot be negative).
* **Return Value:** `bool` (`true` if valid, `false` otherwise).

### `CreateProduct(string _name, string? _imgurl, string? _description, decimal _price, int _instock, Guid _categoryid)`
* **Purpose:** Static factory method to instantiate a new `Product` entity with validated data.
* **Logic:** 
  - Calls `ValidateProduct()`. If validation fails, throws an `ArgumentException`.
  - Generates a new unique `Guid` for `Id`.
  - Initializes `IsActive = true`.
* **Return Value:** A newly constructed `Product` instance.

### `UpdateDetails(string name, string? imgUrl, string? description, decimal price, int inStock, Guid categoryId)`
* **Purpose:** Encapsulates mutations to an existing product's fields, preventing invalid direct state manipulation.
* **Logic:** 
  - Validates updated values using `ValidateProduct()`.
  - Replaces internal fields (`Name`, `ImgUrl`, `Description`, `Price`, `InStock`, `CategoryId`).

### `Deactivate()`
* **Purpose:** Soft-deactivates a product by setting `IsActive = false`.

---

## 3. Commands (Write Operations)

### A. CreateProduct (`CreateProductCommand` & `CreateProductHandler`)
* **Files:**
  - [`CreateProductCommand.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Commands/CreateProduct/CreateProductCommand.cs)
  - [`CreateProductHandler.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Commands/CreateProduct/CreateProductHandler.cs)
* **Method:** `Handle(CreateProductCommand request, CancellationToken cancellationToken)`
* **Execution Flow:**
  1. Calls `Product.CreateProduct(...)` to validate inputs and construct the domain entity.
  2. `dbContext.Products.Add(product)`: Stages the entity in the EF Core change tracker.
  3. `await dbContext.SaveChangesAsync(cancellationToken)`: Commits the insert into PostgreSQL.
  4. `await cache.RemoveAsync("products:all", cancellationToken)`: **Cache Invalidation** — deletes the old cached list in Redis so subsequent read queries fetch fresh data including the new product.
  5. Returns the generated `product.Id` (`Guid`).

---

### B. UpdateProduct (`UpdateProductCommand` & `UpdateProductHandler`)
* **Files:**
  - [`UpdateProductCommand.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Commands/UpdateProduct/UpdateProductCommand.cs)
  - [`UpdateProductHandler.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Commands/UpdateProduct/UpdateProductHandler.cs)
* **Method:** `Handle(UpdateProductCommand request, CancellationToken cancellationToken)`
* **Execution Flow:**
  1. `dbContext.Products.FirstOrDefaultAsync(...)`: Fetches the existing entity from PostgreSQL.
  2. Checks if found: if `null`, returns `false`.
  3. `product.UpdateDetails(...)`: Updates entity properties through domain validation.
  4. `await dbContext.SaveChangesAsync(cancellationToken)`: Commits updates to PostgreSQL.
  5. **Cache Invalidation:**
     - Removes `"products:all"` (the list cache).
     - Removes `$"products:{request.Id}"` (the single item cache).
  6. Returns `true`.

---

### C. DeleteProduct (`DeleteProductCommand` & `DeleteProductHandler`)
* **Files:**
  - [`DeleteProductCommand.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Commands/DeleteProduct/DeleteProductCommand.cs)
  - [`DeleteProductHandler.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Commands/DeleteProduct/DeleteProductHandler.cs)
* **Method:** `Handle(DeleteProductCommand request, CancellationToken cancellationToken)`
* **Execution Flow:**
  1. Finds the product in PostgreSQL by `request.Id`.
  2. If not found, returns `false`.
  3. `dbContext.Products.Remove(product)`: Marks entity for deletion.
  4. `await dbContext.SaveChangesAsync(...)`: Deletes the record from PostgreSQL.
  5. **Cache Invalidation:** Clears `"products:all"` and `$"products:{request.Id}"` from Redis.
  6. Returns `true`.

---

## 4. Queries with Redis Caching (Read Operations)

Queries implement the **Cache-Aside Pattern**:

```mermaid
sequenceDiagram
    participant H as QueryHandler
    participant R as Redis Cache
    participant DB as PostgreSQL DB

    H->>R: 1. GetStringAsync(cacheKey)
    alt Cache Hit (Data Exists in Redis)
        R-->>H: Returns JSON string
        H->>H: 2. Deserialize to DTO & Return
    else Cache Miss (Not in Redis)
        R-->>H: Returns null / empty
        H->>DB: 3. Query DB (AsNoTracking)
        DB-->>H: Returns entities / DTOs
        H->>H: 4. Serialize to JSON
        H->>R: 5. SetStringAsync(cacheKey, json, expiration)
        H-->>H: 6. Return DTOs
    end
```

---

### A. GetProducts (`GetProductsQuery` & `GetProductsHandler`)
* **Files:**
  - [`GetProductsQuery.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Queries/GetProducts/GetProductsQuery.cs)
  - [`GetProductsHandler.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Queries/GetProducts/GetProductsHandler.cs)
* **Method:** `Handle(GetProductsQuery request, CancellationToken cancellationToken)`
* **Key Components:**
  * `CacheKey = "products:all"`: Unique Redis key for all active products.
  * `cache.GetStringAsync(CacheKey)`: Checks Redis memory cache.
  * `JsonSerializer.Deserialize<List<ProductDto>>(cachedData)`: If found, parses JSON directly into DTO list without touching the database.
  * `dbContext.Products.AsNoTracking().Where(p => p.IsActive)...`: On cache miss, queries active products from PostgreSQL. `.AsNoTracking()` provides high performance by disabling EF Core change tracking.
  * `DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) }`: Sets a **Time-To-Live (TTL)** of 10 minutes so cache entries automatically expire if untouched.
  * `cache.SetStringAsync(...)`: Writes the JSON payload into Redis for subsequent requests.

---

### B. GetProductById (`GetProductByIdQuery` & `GetProductByIdHandler`)
* **Files:**
  - [`GetProductByIdQuery.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Queries/GetProductById/GetProductByIdQuery.cs)
  - [`GetProductByIdHandler.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/Products/Queries/GetProductById/GetProductByIdHandler.cs)
* **Method:** `Handle(GetProductByIdQuery request, CancellationToken cancellationToken)`
* **Key Components:**
  * `cacheKey = $"products:{request.Id}"`: Key scoped to the specific product ID.
  * Checks Redis first $\rightarrow$ if miss, queries PostgreSQL with `AsNoTracking()` where `Id == request.Id && IsActive`.
  * Caches single product for 15 minutes TTL before returning `ProductDto?`.

---

## 5. Dependency Injection Registration

Located in [`DependencyInjection.cs`](file:///d:/Project/Shopping%20web/src/Product/Application/DependencyInjection.cs).

### `AddApplicationServices(this IServiceCollection services)`
* **Purpose:** Registers all MediatR requests, handlers, and pipeline behaviors from the `Application` assembly.
* **Method:** `services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly))`
  - Scans `Application.dll` via reflection.
  - Automatically binds all `IRequestHandler<TRequest, TResponse>` implementations into the DI container so calling `mediator.Send(command)` or `mediator.Send(query)` seamlessly routes to the right handler.

---

## 6. Summary Reference of Framework Methods Used

| Method / Class | Origin | Purpose |
| :--- | :--- | :--- |
| `IRequest<TResponse>` | `MediatR` | Marker interface defining a message with a return type `TResponse`. |
| `IRequestHandler<TRequest, TResponse>` | `MediatR` | Interface for the handler containing business logic. |
| `IDistributedCache.GetStringAsync` | .NET Caching | Retrieves cached string data from Redis asynchronously. |
| `IDistributedCache.SetStringAsync` | .NET Caching | Stores string data in Redis with specific expiration policies. |
| `IDistributedCache.RemoveAsync` | .NET Caching | Deletes a key from Redis (used for cache invalidation). |
| `DistributedCacheEntryOptions` | .NET Caching | Configures caching policies such as `AbsoluteExpirationRelativeToNow` (TTL). |
| `JsonSerializer.Serialize / Deserialize` | `System.Text.Json` | Converts C# objects to/from JSON strings for Redis persistence. |
| `AsNoTracking()` | EF Core | Disables entity change tracking for faster, read-only SQL queries. |
| `SaveChangesAsync()` | EF Core | Asynchronously writes all staged modifications to the underlying PostgreSQL database. |
