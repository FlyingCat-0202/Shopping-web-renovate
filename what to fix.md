# System Audit: Issues & Remediation Plan ("What to Fix")

A thorough inspection of the solution revealed several **critical compilation errors**, **distributed transaction (Saga) disconnects**, **flawed business logic**, and **architectural anti-patterns**.

Below is the comprehensive audit broken down by category, with exact causes and instructions on how to fix them.

---

## 1. Critical Errors (Build & Runtime Crashes)

### ❌ CS1501 Compilation Error in `UpdateOrderHandler.cs`
* **File:** `src/Order/Application/Orders/Commands/UpdateOrder/UpdateOrderHandler.cs` (Line 26)
* **Problem:** Calls:
  ```csharp
  order.Update(request.CreatedAt, request.Total, request.Status, request.IsPaid);
  ```
  However, `Order.cs` (Line 52) only accepts 3 parameters: `Update(DateTime? createdAt, decimal? total, OrderStatus? status)`. It provides a separate method `order.Paid()` for setting payment state.
* **Fix:**
  ```csharp
  order.Update(request.CreatedAt, request.Total, request.Status);
  if (request.IsPaid) 
  {
      order.Paid();
  }
  ```

---

### ❌ EF Core Runtime Crash: `OrderState` (Saga) Missing in `OrderDbContext`
* **Files:** `src/Order/Infrastructure/OrderDbContext.cs` and `src/Order/Infrastructure/OrderStateMap.cs`
* **Problem:** In `Program.cs`, MassTransit is configured to use `OrderDbContext` for the Saga repository:
  ```csharp
  r.ExistingDbContext<OrderDbContext>();
  ```
  In `OrderDbContext.cs`, the configuration uses:
  ```csharp
  modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderDetailConfiguration).Assembly);
  ```
  `OrderStateMap` inherits from MassTransit's `SagaClassMap<OrderState>`, **not** EF Core's `IEntityTypeConfiguration<T>`. EF Core's `ApplyConfigurationsFromAssembly` **completely ignores it**.
* **Impact:** At runtime or during EF Core migrations, EF Core will throw:
  `InvalidOperationException: The entity type 'OrderState' was not found. Ensure that the entity type has been added to the model.`
* **Fix:** Add this to `OnModelCreating` in `OrderDbContext.cs`:
  ```csharp
  modelBuilder.AddSagaClassMap<OrderStateMap>();
  ```

---

## 2. Distributed Transaction & Saga Flaws

```mermaid
flowchart TD
    subgraph SAGA ["MassTransit Saga State Machine"]
        Submitted -->|StockReserveFail| CancelledSaga["Saga: Cancelled"]
        AwaitingPayment -->|PaymentFail| CancelledSaga
        AwaitingPayment -->|PaymentSuccess| CompletedSaga["Saga: Completed"]
        Submitted -->|COD + StockOK| CompletedSaga
    end

    subgraph DB ["PostgreSQL Orders Table"]
        PendingDB["Order.Status = Pending"]
    end

    CancelledSaga -.->|MISSING: Never updates Order.Status| PendingDB
    CompletedSaga -.->|MISSING: Never updates Order.Status| PendingDB
```

### ❌ The Saga State Machine is Disconnected from the `Orders` Table
* **Problem:**
  1. When stock reservation fails or payment fails, the Saga transitions to `Cancelled`. **Nothing updates the `Orders` table row in PostgreSQL**! The order permanently stays `OrderStatus.Pending`.
  2. When checkout succeeds (CreditCard or COD), the Saga transitions to `Completed`. **Nothing updates the order status to `OrderStatus.Paid` or `OrderStatus.Processing`**!
  3. `PaymentSuccessfulConsumer.cs` was created to mark `order.Paid()`, but:
     - It is **never registered** in MassTransit in `Order/API/Program.cs`.
     - Inside its code, it calls `order.Paid();` but **never calls `await dbContext.SaveChangesAsync();`**.
     - Even if registered, COD orders never receive `PaymentSuccessful`, so COD orders would remain `Pending` and unpaid forever.
* **Fix:**
  - In `OrderStateMachine`:
    ```csharp
    // When order is cancelled (stock fail or payment fail) -> Publish OrderCancelledEvent(CorrelationId)
    // When order is completed (COD or card success) -> Publish OrderCompletedEvent(CorrelationId, UserId)
    ```
  - Create consumers in the `Order` service to update `order.ChangeStatus(OrderStatus.Cancelled)` or `order.ChangeStatus(OrderStatus.Processing)` and call `await dbContext.SaveChangesAsync()`.

---

### ❌ Zombie Sagas (Database Row Leak)
* **File:** `src/Order/Application/Sagas/OrderStateMachine.cs`
* **Problem:** MassTransit Sagas remain stored in PostgreSQL indefinitely unless explicitly marked finalized.
* **Fix:** In `OrderStateMachine`:
  ```csharp
  SetCompletedWhenFinalized();
  ```
  And when reaching `Completed` or `Cancelled`:
  ```csharp
  .TransitionTo(Completed)
  .Finalize()
  ```
  This automatically purges or marks closed the transient saga record in PostgreSQL.

---

### ❌ Silent Exception Swallowing in `OrderCreatedConsumer`
* **File:** `src/Product/Application/Products/Consumers/OrderCreatedConsumer.cs` (Line 33)
* **Problem:**
  ```csharp
  catch (Exception e)
  {
      logger.LogError(e, $"An error occured when reserving stock for order: {context.Message.OrderId}");            
  }
  ```
  If a database deadlock or timeout occurs, the exception is swallowed without re-throwing and without publishing `StockReservationFailed`.
* **Impact:** MassTransit ACKs the message as successfully processed. Neither `StockReservationSuccessful` nor `StockReservationFailed` is ever published. The checkout Saga **hangs indefinitely**.
* **Fix:** Either rethrow with `throw;` (so MassTransit retries), or publish `StockReservationFailed` before logging.

---

### ❌ Missing Outbox in `Product` Service
* **File:** `src/Product/API/Program.cs` (Line 19)
* **Problem:** `Order` service has `x.AddEntityFrameworkOutbox<OrderDbContext>()`, but `Product` service does **not**.
* **Impact:** If the `Product` service deducts stock in PostgreSQL and the network or RabbitMQ flickers before `publishEndpoint.Publish(...)` finishes, the stock deduction commits to the DB, but the event is lost forever. The Saga never continues.

---

## 3. Business Logic & Domain Flaws

### ❌ `CreateOrder` Never Saves `OrderDetails`
* **File:** `src/Order/Application/Orders/Commands/CreateOrder/CreateOrderHandler.cs` (Line 25)
* **Problem:**
  ```csharp
  Order od = Order.Create(userId, request.Total);
  dbContext.Add(od);
  await publishEndpoint.Publish(new OrderCreatedEvent(..., request.items, ...));
  await dbContext.SaveChangesAsync();
  ```
  `request.items` is passed to the event, but `od.OrderDetails` is **never populated**!
  The `OrderDetails` table in PostgreSQL is left completely empty. Any call to `GET /api/order/{id}` returns an order with zero items (`items: []`).
* **Fix:** Add the line items into `od.OrderDetails` (or via `dbContext.OrderDetails.AddRange(...)`) during `CreateOrderHandler`.

---

### ❌ Security Flaw: Client Dictates Order Total
* **File:** `src/Order/Application/Orders/Commands/CreateOrder/CreateOrderCommand.cs` (Line 8)
* **Problem:** The endpoint allows the client to send `decimal Total` in the JSON request body.
* **Impact:** A malicious user can send `"Total": 0.01` for $1,000 worth of goods.
* **Fix:** Total must be calculated server-side based on actual item prices $\sum (\text{UnitPrice} \times \text{Quantity})$, never trusted from the client payload.

---

### ❌ Ghost Execution in `DeleteOrderDetaiHandler.cs`
* **File:** `src/Order/Application/Orders/Commands/DeleteOrderDetail/DeleteOrderDetaiHandler.cs` (Line 24)
* **Problem:**
  ```csharp
  var od = await dbContext.OrderDetails.FirstOrDefaultAsync(...);
  od?.DeleteOrderDetail();
  // <--- await dbContext.SaveChangesAsync() is NEVER CALLED!
  ```
  The handler removes the cache, returns `true`, but **never saves changes to the database**. The item is never deleted.

---

### ❌ Concurrency & Edge-Cases in `DeductStockHandler`
* **File:** `src/Product/Application/Products/Commands/DeductStock/DeductStockHandler.cs` (Lines 19-32)
* **Problems:**
  1. **Empty list crash:** If `request.items` is empty, `valueList` is `""`. PostgreSQL fails with a syntax error at `VALUES ()`.
  2. **Duplicate product IDs:** If an order has duplicate line items for the same `ProductId`, PostgreSQL's `UPDATE ... FROM order_items` exhibits non-deterministic behavior. Items must be grouped by ID first:
     ```csharp
     var grouped = request.items
         .GroupBy(i => i.ProductId)
         .Select(g => new OrderItemDTO(g.Key, g.Sum(x => x.Quantity)))
         .OrderBy(i => i.ProductId)
         .ToList();
     ```

---

## 4. Caching & Resilience Anti-Patterns

### ❌ Redis Outage Triggers API 404 (Cache Fallback Broken)
* **File:** `src/Order/Application/Orders/Queries/GetOrderById/GetOrderByIdHandler.cs` (Lines 33-37)
* **Problem:**
  ```csharp
  try {
      byte[]? cacheData = await cache.GetAsync(cacheKey, cancellationToken);
      ...
  }
  catch (Exception e) {
      logger.LogWarning(e, "Failed to get order by id cache data, order id: {id}", request.Id);
      return null; // <--- FATAL BUG!
  }
  ```
  If Redis is down or timing out, the method returns `null` (causing a 404 Not Found response to the user), completely skipping PostgreSQL!
* **Fix:** The `catch` block should only log a warning and let execution fall through to query PostgreSQL.

---

### ❌ Broken Cache Invalidation on Paginated Lists
* **Problem:**
  - Queries store keys like: `orders:page:1:size:10` and `products:page:1:size:10`.
  - Commands attempt invalidation via: `await cache.RemoveAsync("orders:all")` and `await cache.RemoveAsync("products:all")`.
  - Redis `IDistributedCache` **does not support wildcards** (`*`). Calling `RemoveAsync("orders:all")` does not delete any of the paginated keys.
* **Impact:** Newly created or updated products and orders will not appear on paginated endpoints for 5–10 minutes until TTL expires.

---

## 5. Aspire & Microservices Architecture

### ❌ Database-Per-Service Violation in Aspire
* **File:** `AppHost/Program.cs` (Lines 3-25)
* **Problem:**
  ```csharp
  var postgres = builder.AddPostgres("postgres").WithPgAdmin();
  ...
  ProductApi.WithReference(postgres);
  OrderApi.WithReference(postgres);
  User.WithReference(postgres);
  Cart.WithReference(postgres);
  ```
  All 4 microservices connect to the single default database catalog (`postgres`).
* **Impact:**
  - Violates the core microservice principle of **Database-per-Service**.
  - A migration in one service can lock or collide with tables from another service.
* **Fix:** Define independent databases in Aspire:
  ```csharp
  var postgres = builder.AddPostgres("postgres-server").WithPgAdmin();
  var productDb = postgres.AddDatabase("productdb");
  var orderDb = postgres.AddDatabase("orderdb");
  var userDb = postgres.AddDatabase("userdb");
  var cartDb = postgres.AddDatabase("cartdb");

  ProductApi.WithReference(productDb);
  OrderApi.WithReference(orderDb);
  User.WithReference(userDb);
  Cart.WithReference(cartDb);
  ```

---

## Priority Action Plan

1. **Fix compilation & runtime crashes:**
   - Correct `UpdateOrderHandler.cs` (line 26).
   - Register `modelBuilder.AddSagaClassMap<OrderStateMap>()` in `OrderDbContext.cs`.
2. **Fix missing database updates:**
   - Add `await dbContext.SaveChangesAsync()` in `DeleteOrderDetaiHandler.cs`.
   - Save `OrderDetails` when creating an order in `CreateOrderHandler.cs`.
   - Wire consumer events so the `Orders` table actually updates to `Paid` / `Processing` or `Cancelled` when the Saga completes or fails.
3. **Fix Saga resilience:**
   - Add transactional outbox to `Product` service.
   - Re-throw or publish failure in `OrderCreatedConsumer` catch block.
   - Add `SetCompletedWhenFinalized()` and `.Finalize()` to `OrderStateMachine`.
4. **Fix caching resilience:**
   - Remove `return null;` in `GetOrderByIdHandler`'s Redis catch block so it falls back to DB.
