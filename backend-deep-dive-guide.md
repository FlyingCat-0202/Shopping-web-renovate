# .NET Backend Deep-Dive Guide: Auth, Testing & Validation/Error Handling

> Tailored directly to your **ShoppingWeb** microservices codebase (`User`, `Product`, `Cart`, `Order`, `Gateway`, `ServiceDefaults`).  
> Goal: Understand these three pillars deeply enough to **implement them cleanly** and **answer Junior/Mid-level interview questions with confidence**.

---

## Table of Contents
1. [Pillar 1: JWT Authentication, Refresh Tokens & Role Authorization](#pillar-1-jwt-authentication-refresh-tokens--role-authorization)
2. [Pillar 2: Unit & Integration Testing (xUnit, Mocking & MassTransit Saga Tests)](#pillar-2-unit--integration-testing-xunit-mocking--masstransit-saga-tests)
3. [Pillar 3: Input Validation & Proper Error Responses (FluentValidation, Result Pattern & ProblemDetails)](#pillar-3-input-validation--proper-error-responses-fluentvalidation-result-pattern--problemdetails)
4. [Implementation Roadmap Checklist](#implementation-roadmap-checklist)

---

# Pillar 1: JWT Authentication, Refresh Tokens & Role Authorization

## 1.1 Core Concepts (First Principles)

### Authentication vs. Authorization (#1 Interview Question)
| Term | Question It Answers | HTTP Status When It Fails | Example in ShoppingWeb |
| :--- | :--- | :--- | :--- |
| **Authentication (AuthN)** | *"Who are you?"* | **`401 Unauthorized`** *(actually means "Unauthenticated")* | User sends no token, an expired token, or a fake token. |
| **Authorization (AuthZ)** | *"Are you allowed to do this?"* | **`403 Forbidden`** | Logged-in `"Customer"` tries to call `DELETE /api/product/{id}` or `GET /api/order` (Admin-only). |

---

### What Is Inside a JWT (JSON Web Token)?
A JWT is just three Base64Url-encoded parts separated by dots: `Header.Payload.Signature`.

1. **Header:** Algorithm & type
   ```json
   { "alg": "HS256", "typ": "JWT" }
   ```
2. **Payload (Claims):** Facts about the user + expiration
   ```json
   {
     "sub": "8d1f4b2e-...",          // Subject = User.Id
     "email": "alice@example.com",
     "role": "Customer",             // Or "Admin"
     "iat": 1733100000,              // Issued At (Unix seconds)
     "exp": 1733100900,              // Expires At (+15 minutes)
     "iss": "shoppingweb-user-api",  // Issuer
     "aud": "shoppingweb-services"   // Audience
   }
   ```
3. **Signature:** Cryptographic proof that **nobody tampered with Header or Payload**:
   ```text
   Signature = HMAC_SHA256(Base64Url(Header) + "." + Base64Url(Payload), SecretKey)
   ```

> **CRITICAL INTERVIEW FACT:**  
> **JWTs are SIGNED, NOT ENCRYPTED.** Anyone (including the user or an attacker) can Base64-decode the Payload and read every claim inside it! Never put passwords or secrets inside JWT claims.  
> What protects you is the **Signature**: if a user decodes their JWT, changes `"role": "Customer"` to `"role": "Admin"`, and sends it back, they don't know your server's `SecretKey`—so the signature won't match and ASP.NET Core immediately rejects it with `401`.

---

## 1.2 Why Do We Need BOTH Access Tokens AND Refresh Tokens?

A classic interview trap: *"Why not just give the user a 30-day JWT Access Token on login and skip Refresh Tokens?"*

Because **JWT Access Tokens are stateless**:
- Your `order-api` and `product-api` validate a JWT purely by checking its math signature + `exp` timestamp in memory (**0 database queries!**).
- **The downside:** Because there is no DB check, **you cannot easily revoke a valid JWT** before it expires! If an attacker steals a 30-day JWT, or an Admin bans a user, that user still has access for 30 days.

### The Industry Solution: Short-Lived Access Token + Long-Lived Refresh Token

```mermaid
sequenceDiagram
    participant C as Client (Frontend)
    participant U as User API (Auth)
    participant DB as UserDb (Postgres)
    participant O as Order API

    C->>U: 1. POST /api/user/login (email, password)
    U->>DB: Verify BCrypt/PBKDF2 PasswordHash & save RefreshToken hash
    U-->>C: AccessToken (15 min) + RefreshToken (7 days, HttpOnly Cookie)

    C->>O: 2. POST /api/order (Authorization: Bearer <AccessToken>)
    Note over O: Validates JWT signature & exp in memory (0 DB hits!)
    O-->>C: 201 Created

    Note over C: 15 minutes later, AccessToken expires...
    C->>O: 3. GET /api/order/my-orders (expired AccessToken)
    O-->>C: 401 Unauthorized

    C->>U: 4. POST /api/user/refresh (sends RefreshToken)
    U->>DB: Check RefreshToken exists, not revoked, not expired -> Rotate!
    U-->>C: New AccessToken (15 min) + New RefreshToken (7 days)
```

- **Access Token (10–15 minutes):** Used on every API call (`Authorization: Bearer ...`). Fast, stateless, zero DB load. If stolen, it dies in 15 minutes.
- **Refresh Token (7–30 days):** Random opaque string (`RandomNumberGenerator.GetBytes(64)`), **stored hashed in `UserDbContext`**, only ever sent to `POST /api/user/refresh`.
  - If an Admin bans a user or the user clicks "Logout from all devices", you mark their `RefreshToken` rows `IsRevoked = true` in Postgres—within 15 minutes at most, they are completely locked out.
  - **Refresh Token Rotation:** Every time `/refresh` is called, invalidate the old refresh token and issue a brand-new one. If an already-used refresh token is ever sent again, you know a token theft happened and revoke *all* tokens for that user!

---

## 1.3 How JWT Works Across Your Microservices (`Gateway` + 4 APIs)

### Symmetric (`HS256`) vs. Asymmetric (`RS256`) Keys in Microservices
- **Symmetric (`HS256`):** One shared secret string (`Jwt:SecretKey`) known by `user-api`, `gateway`, `order-api`, `product-api`, and `cart-api`. Simpler to set up locally in Aspire. *(Downside: if `cart-api` is compromised, its secret could forge tokens.)*
- **Asymmetric (`RS256` — Production Gold Standard):**
  - **Only `user-api`** holds the **Private Key** (only `user-api` can *create/sign* tokens).
  - `gateway`, `order-api`, `product-api`, and `cart-api` only hold the **Public Key** (they can *verify* tokens, never forge them).

### Fixing the Security Flaw in Your Current `OrderEndpoint.cs`
Right now in `src/Order/API/Endpoint/OrderEndpoint.cs`:
```csharp
// ❌ CURRENT: Anyone can pass ANYONE ELSE'S UserId in the JSON body!
group.MapPost("/", async (CreateOrderCommand command, ISender sender) => ...);
```

With JWT Authentication enabled in `ServiceDefaults/Extensions.cs`, ASP.NET Core populates `ClaimsPrincipal user` automatically from the verified JWT:

```csharp
// ✅ SECURE: UserId comes from the verified JWT token, NEVER from the client JSON body!
public record CreateOrderRequest(
    PaymentMethod PaymentMethod,
    List<Guid>? SelectedProductIds = null
);

group.MapPost("/", async (CreateOrderRequest req, ClaimsPrincipal user, ISender sender) =>
{
    var userIdClaim = user.FindFirstValue(ClaimTypes.NameIdentifier); // "sub" claim
    if (!Guid.TryParse(userIdClaim, out var userId))
        return Results.Unauthorized();

    var command = new CreateOrderCommand(userId, req.PaymentMethod, req.SelectedProductIds);
    var result = await sender.Send(command);
    // ...
})
.RequireAuthorization(); // Returns 401 if not logged in!
```

And for Admin-only endpoints (like `GET /api/order` or `POST /api/product`):
```csharp
// Add `public string Role { get; private set; } = "Customer";` to User.cs
// Put `new Claim(ClaimTypes.Role, user.Role)` when generating JWT in user-api

group.MapGet("/", async (int? pageNumber, int? pageSize, ISender sender) => ...)
     .RequireAuthorization(policy => policy.RequireRole("Admin"));
// Customer token -> 403 Forbidden
// Missing/invalid token -> 401 Unauthorized
// Admin token -> 200 OK
```

*(Note: In Minimal APIs like yours, you use `.RequireAuthorization(...)` on endpoints or `MapGroup`s. In MVC Controllers, the exact same underlying system is triggered by the `[Authorize(Roles = "Admin")]` attribute!)*

---

## 1.4 Top Interview Questions on Pillar 1
1. **Q: Where do you validate JWTs—only in YARP Gateway, or in each microservice too?**  
   **A:** Validate in **both** (Defense in Depth) or validate signature at Gateway + shared `AddJwtBearer()` in `ServiceDefaults`. Even if YARP blocks unauthenticated requests at the edge, your microservices (`order-api`, `cart-api`) still need `ClaimsPrincipal` (`UserId`, `Role`) to enforce business rules (e.g., *"Does Order X actually belong to User Y?"*).
2. **Q: How do you log out a user when using JWT?**  
   **A:** Delete the token on the client AND revoke the `RefreshToken` in Postgres. If immediate revocation of the 15-minute Access Token is required (e.g., password changed or account hacked), store revoked token IDs (`jti` claim) or a user `security_stamp` in **Redis** with a 15-minute TTL and check Redis in `OnTokenValidated`.

---

# Pillar 2: Unit & Integration Testing (`xUnit`, Mocking & MassTransit Saga Tests)

## 2.1 Why Tests Matter (and the Testing Pyramid)

Interviewers ask about testing to see if you write **decoupled, testable code** and know the difference between a **Unit Test** and an **Integration Test**:

| Test Type | Speed | Real DB / Broker? | What It Tests in ShoppingWeb | Tools |
| :--- | :--- | :--- | :--- | :--- |
| **1. Domain Unit Tests** | ~1 ms | No | Pure C# domain rules (`User.Create`, `Order.AddDetail`, `Order.Paid`). | `xUnit`, `FluentAssertions` |
| **2. Application Unit Tests** | ~5 ms | No (Uses Mocks / Fakes) | Handler orchestration (`CreateOrderHandler`: empty cart, out-of-stock, server-side total math). | `xUnit`, `NSubstitute` (or `Moq`) |
| **3. Saga State Machine Tests** | ~50 ms | In-Memory Bus | Full `OrderStateMachine` transitions (`OrderCreated` → `StockReserveSuccess` → `PaymentTimeout`). | `MassTransit.Testing` (`ITestHarness`) |
| **4. Integration Tests** | ~2–5 s | **Yes** (Docker Postgres) | Raw SQL queries like `DeductStockHandler` CTE & EF migrations against real PostgreSQL. | `xUnit`, `Testcontainers.PostgreSql` |

> **CRITICAL RULE:** You CANNOT unit-test `DeductStockHandler`'s raw PostgreSQL SQL (`SqlQueryRaw<Guid>("WITH order_items ...")`) with a mock or EF InMemory—because mocks don't run SQL! Raw SQL & EF queries belong in **Integration Tests**, while business logic & orchestration belong in **Unit Tests**.

---

## 2.2 Core `xUnit` Mechanics: AAA, `[Fact]` vs `[Theory]`, and Mocking

### 1. The AAA Pattern & Naming Convention
Name tests as: `MethodOrUnit_Scenario_ExpectedResult`  
Structure every test into three clear blocks:
- **Arrange:** Set up inputs, entities, and fake dependencies.
- **Act:** Call the single method/handler being tested.
- **Assert:** Verify the return value and side effects.

### 2. `[Fact]` vs `[Theory]`
- **`[Fact]`:** A test with one fixed scenario (no parameters).
- **`[Theory]` + `[InlineData(...)]`:** Runs the **same** test logic across multiple edge-case inputs!

```csharp
public class UserDomainTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_WithEmptyUsername_ThrowsArgumentException(string? invalidUsername)
    {
        // Act & Assert
        Assert.ThrowsAny<ArgumentException>(() =>
            User.Create(invalidUsername!, "hashed_pw", "test@mail.com"));
    }

    [Fact]
    public void Create_WithMixedCaseEmail_NormalizesToLowercase()
    {
        // Arrange & Act
        var user = User.Create("Alice", "hashed_pw", "  ALICE@Example.COM ");

        // Assert
        Assert.Equal("alice@example.com", user.Email);
        Assert.Equal("alice", user.Username);
    }
}
```

---

## 2.3 How Mocking (`NSubstitute` / `Moq`) Works on `CreateOrderHandler`

Look at the constructor of your `CreateOrderHandler`:
```csharp
public class CreateOrderHandler(
    OrderDbContext dbContext,
    ICartService cartService,         // <-- HTTP call to cart-api!
    IProductService productService,   // <-- HTTP call to product-api!
    IDistributedCache cache,          // <-- Redis!
    ILogger<CreateOrderHandler> logger,
    IPublishEndpoint publishEndpoint  // <-- RabbitMQ Outbox!
)
```
Because you used **interfaces** (`ICartService`, `IProductService`, `IPublishEndpoint`), in a unit test you **do NOT need `cart-api`, `product-api`, Redis, or RabbitMQ running**!  
A mocking library (`NSubstitute` is cleaner and 100% free without Moq's past SponsorLink controversy, though knowing both is trivial) generates fake implementations in memory at runtime:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using MassTransit;
using NSubstitute;
using SharedContracts;
using ShoppingWeb.Ordering.Application.Common.DTOs;
using ShoppingWeb.Ordering.Application.Common.Interfaces;
using ShoppingWeb.Ordering.Application.Orders.Commands.CreateOrder;
using ShoppingWeb.Ordering.Infrastructure;
using Xunit;

public class CreateOrderHandlerTests
{
    private static OrderDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<OrderDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new OrderDbContext(options);
    }

    [Fact]
    public async Task Handle_WhenProductOutOfStock_ReturnsNullAndDoesNotPublishEvent()
    {
        // 1. ARRANGE
        await using var db = CreateInMemoryDb();
        var cartService = Substitute.For<ICartService>();
        var productService = Substitute.For<IProductService>();
        var cache = Substitute.For<IDistributedCache>();
        var publishEndpoint = Substitute.For<IPublishEndpoint>();

        var userId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        // Tell fake CartService: user wants 5 items
        cartService.GetCartByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new CartResponseDto(userId, [new CartItemDto(productId, Quantity: 5)]));

        // Tell fake ProductService: only 2 items in stock!
        productService.GetProductByIdAsync(productId, Arg.Any<CancellationToken>())
            .Returns(new ProductResponseDto(productId, "Mechanical Keyboard", 100m, InStock: 2, IsActive: true));

        var handler = new CreateOrderHandler(
            db, cartService, productService, cache,
            NullLogger<CreateOrderHandler>.Instance, publishEndpoint);

        // 2. ACT
        var orderId = await handler.Handle(
            new CreateOrderCommand(userId, PaymentMethod.CreditCard),
            CancellationToken.None);

        // 3. ASSERT
        Assert.Null(orderId);
        Assert.Empty(db.Orders); // Nothing saved to DB
        await publishEndpoint.DidNotReceive()
            .Publish(Arg.Any<OrderCreatedEvent>(), Arg.Any<CancellationToken>()); // No Saga started!
    }

    [Fact]
    public async Task Handle_ValidCart_CalculatesAuthoritativeTotalAndPublishesOrderCreatedEvent()
    {
        // 1. ARRANGE
        await using var db = CreateInMemoryDb();
        var cartService = Substitute.For<ICartService>();
        var productService = Substitute.For<IProductService>();
        var cache = Substitute.For<IDistributedCache>();
        var publishEndpoint = Substitute.For<IPublishEndpoint>();

        var userId = Guid.NewGuid();
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();

        cartService.GetCartByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new CartResponseDto(userId, [
                new CartItemDto(p1, Quantity: 2), // 2 * $50 = $100
                new CartItemDto(p2, Quantity: 3)  // 3 * $10 = $30
            ]));

        productService.GetProductByIdAsync(p1, Arg.Any<CancellationToken>())
            .Returns(new ProductResponseDto(p1, "Mouse", 50m, InStock: 10, IsActive: true));
        productService.GetProductByIdAsync(p2, Arg.Any<CancellationToken>())
            .Returns(new ProductResponseDto(p2, "Pad", 10m, InStock: 10, IsActive: true));

        var handler = new CreateOrderHandler(
            db, cartService, productService, cache,
            NullLogger<CreateOrderHandler>.Instance, publishEndpoint);

        // 2. ACT
        var orderId = await handler.Handle(
            new CreateOrderCommand(userId, PaymentMethod.CreditCard),
            CancellationToken.None);

        // 3. ASSERT
        Assert.NotNull(orderId);
        var savedOrder = await db.Orders.Include(o => o.OrderDetails).SingleAsync();
        Assert.Equal(130m, savedOrder.Total); // Verified server-side math ($100 + $30)
        Assert.Equal(2, savedOrder.OrderDetails.Count);

        await publishEndpoint.Received(1).Publish(
            Arg.Is<OrderCreatedEvent>(e => e.OrderId == orderId && e.UserId == userId),
            Arg.Any<CancellationToken>());
    }
}
```

---

## 2.4 Testing Your `OrderStateMachine` Saga (The Portfolio Superstar Test)

MassTransit ships a built-in in-memory `ITestHarness` (inside the regular `MassTransit` NuGet package!) that lets you test **your entire `OrderStateMachine`—including the 15-minute `PaymentTimeout`—in 50 milliseconds** without waiting 15 real minutes!

```csharp
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using SharedContracts;
using ShoppingWeb.Ordering.Application.Sagas;
using ShoppingWeb.Ordering.Domain;
using Xunit;

public class OrderStateMachineTests
{
    [Fact]
    public async Task CreditCardOrder_WhenPaymentTimesOut_RestoresStockAndCancelsOrder()
    {
        // 1. ARRANGE: Spin up MassTransit's In-Memory Test Harness + Saga
        await using var provider = new ServiceCollection()
            .AddMassTransitTestHarness(x =>
            {
                x.AddDelayedMessageScheduler();
                x.AddSagaStateMachine<OrderStateMachine, OrderState>();
            })
            .BuildServiceProvider(true);

        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        var orderId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var items = new List<OrderItemDTO> { new(Guid.NewGuid(), 2) };

        // 2. ACT: Send OrderCreated -> StockReserveSuccess
        await harness.Bus.Publish(new OrderCreatedEvent(
            orderId, userId, items, PaymentMethod.CreditCard, DateTime.UtcNow));

        var sagaHarness = harness.GetSagaStateMachineHarness<OrderStateMachine, OrderState>();
        Assert.True(await sagaHarness.Created.Any(x => x.CorrelationId == orderId));

        await harness.Bus.Publish(new StockReservationSuccessful(orderId));

        // Verify Saga entered AwaitingPayment and published ProcessCardPayment
        Assert.NotNull(await sagaHarness.Exists(orderId, x => x.AwaitingPayment));
        Assert.True(await harness.Published.Any<ProcessCardPayment>(x => x.Context.Message.OrderId == orderId));

        // Advance virtual clock (or simulate OrderPaymentTimeout delivery directly)
        await harness.Bus.Publish(new OrderPaymentTimeout(orderId));

        // 3. ASSERT: Compensating actions published!
        Assert.True(await harness.Published.Any<RestoreStockCommand>(
            x => x.Context.Message.OrderId == orderId));
        Assert.True(await harness.Published.Any<OrderCancelledEvent>(
            x => x.Context.Message.OrderId == orderId &&
                 x.Context.Message.Reason == "Payment timed out"));
    }
}
```
> **Imagine showing that test in a Fresher interview.** You prove you didn't just copy-paste a Saga—you know how to verify distributed compensating transactions automatically.

---

# Pillar 3: Input Validation & Proper Error Responses (`FluentValidation`, `Result<T>` & `ProblemDetails`)

## 3.1 The Problem in Your Current Codebase

Look at `CreateOrderHandler.cs` + `OrderEndpoint.cs` right now:
1. Empty `UserId` → `return null;`
2. Empty Cart → `return null;`
3. Product not found / inactive → `return null;`
4. Insufficient stock (`InStock < Quantity`) → `return null;`
5. Database crash (`catch (Exception)`) → `return null;`

And in `OrderEndpoint.cs`:
```csharp
return result != null
    ? Results.Created($"/api/order/{result}", result)
    : Results.BadRequest(new { Message = "Failed to create order." });
```
Every single failure—even a **500 Postgres crash** or **409 Out of Stock**—returns `400 Bad Request: "Failed to create order."`! The frontend cannot tell the user *"Sorry, only 2 keyboards left in stock"*, and ops cannot see `500` alerts when Postgres goes down.

---

## 3.2 Separating the 3 Layers of Errors in Clean Architecture

A clean .NET backend separates errors into **3 distinct layers**:

```mermaid
flowchart LR
    Req["HTTP Request"] --> FV["1. FluentValidation\n(MediatR Pipeline)"]
    FV -->|"Invalid shape/format"| R400["400 ValidationProblem\n(field-level errors)"]
    FV -->|"Valid input"| Handler["2. MediatR Handler\n(Result<T>)"]
    Handler -->|"Business rule failed"| R4xx["404 / 409 / 422\nProblemDetails"]
    Handler -->|"Success"| R2xx["200 OK / 201 Created"]
    Handler -.->|"Unhandled DB/Network Exception"| GEH["3. Global IExceptionHandler"]
    GEH --> R500["500 ProblemDetails\n(safe message + TraceId)"]
```

---

### Layer 1: Input Validation (`FluentValidation` + MediatR `IPipelineBehavior`)
- **Purpose:** Reject garbage requests **before** touching Postgres, Redis, or HTTP clients.
- **Examples:** `PageSize` is `-5` or `999999`, `Email` is `"not-an-email"`, `Price <= 0`, `Quantity <= 0`.

**Step A — Write a validator next to your Command/Query:**
```csharp
using FluentValidation;

public class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Product name is required.")
            .MaximumLength(200);

        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("Price must be greater than 0.");

        RuleFor(x => x.InStock)
            .GreaterThanOrEqualTo(0).WithMessage("Stock cannot be negative.");
    }
}
```

**Step B — Run ALL validators automatically via MediatR `IPipelineBehavior`:**  
Instead of manually calling `validator.ValidateAsync()` inside 30 different handlers, MediatR's pipeline intercepts **every** `sender.Send(...)` call automatically!

```csharp
public class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any())
            return await next();

        var context = new ValidationContext<TRequest>(request);
        var validationResults = await Task.WhenAll(
            validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var failures = validationResults
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (failures.Count != 0)
            throw new ValidationException(failures); // Caught globally -> 400 ValidationProblem!

        return await next();
    }
}
```

---

### Layer 2: Business Rule Errors (`Result<T>` Pattern — No More Returning `null`!)

Why use `Result<T>` instead of throwing exceptions for `"Out of Stock"`?
1. **Exceptions are expensive** (capturing stack traces) and act like hidden `goto` statements—expected business outcomes (*"item out of stock"*, *"wrong password"*) are **not** exceptional crashes!
2. **Explicit signatures:** `IRequest<Result<Guid>>` tells every developer reading the code that this command can return either a `Guid` or a typed `Error`.

**A clean, 25-line `Result<T>` class (zero external libraries needed):**
```csharp
public enum ErrorType
{
    Validation, // -> 400 Bad Request
    NotFound,   // -> 404 Not Found
    Conflict,   // -> 409 Conflict (e.g., Out of stock, Duplicate email)
    Unauthorized, // -> 401
    Forbidden   // -> 403
}

public record Error(string Code, string Description, ErrorType Type);

public class Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public Error? Error { get; }

    private Result(T value) { IsSuccess = true; Value = value; }
    private Result(Error error) { IsSuccess = false; Error = error; }

    public static Result<T> Success(T value) => new(value);
    public static Result<T> Failure(Error error) => new(error);
}
```

**Look how clean `CreateOrderHandler` becomes:**
```csharp
if (cart is null || cart.Items.Count == 0)
{
    return Result<Guid>.Failure(new Error(
        "Order.EmptyCart",
        "Your cart is empty.",
        ErrorType.Validation)); // -> 400
}

if (product is null || !product.IsActive)
{
    return Result<Guid>.Failure(new Error(
        "Order.ProductUnavailable",
        $"Product '{cartItem.ProductId}' is no longer available.",
        ErrorType.NotFound)); // -> 404
}

if (product.InStock < cartItem.Quantity)
{
    return Result<Guid>.Failure(new Error(
        "Order.InsufficientStock",
        $"Only {product.InStock} units of '{product.Name}' left in stock.",
        ErrorType.Conflict)); // -> 409 Conflict!
}

// Notice: NO blanket `catch (Exception) { return null; }` swallowing DB crashes!
// Let real DB crashes bubble up to GlobalExceptionHandler -> 500!
return Result<Guid>.Success(od.Id);
```

---

### Layer 3: RFC 9457 `ProblemDetails` & Global `IExceptionHandler`

**What is `ProblemDetails`?**  
Instead of every developer inventing random error JSON shapes (`{ message: ... }`, `{ error: ... }`, `{ err_msg: ... }`), **RFC 9457 (`ProblemDetails`)** is the official web standard built directly into ASP.NET Core:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Order.InsufficientStock",
  "status": 409,
  "detail": "Only 2 units of 'Mechanical Keyboard' left in stock.",
  "traceId": "00-9f8a7b6c5d4e3f2a1b0c-1234567890ab-01"
}
```
Notice `traceId`—when a user reports an error, you paste that `traceId` into your **.NET Aspire Dashboard Traces tab** and immediately see the exact HTTP request, SQL query, and log across `gateway` → `order-api` → `product-api`!

**1. Helper extension for `Result<T>` in Minimal APIs (`OrderEndpoint.cs`):**
```csharp
public static IResult ToProblemResult<T>(this Result<T> result)
{
    var error = result.Error!;
    var statusCode = error.Type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status500InternalServerError
    };

    return Results.Problem(
        title: error.Code,
        detail: error.Description,
        statusCode: statusCode);
}

// Inside OrderEndpoint.cs:
group.MapPost("/", async (CreateOrderCommand command, ISender sender) =>
{
    var result = await sender.Send(command);
    return result.IsSuccess
        ? Results.Created($"/api/order/{result.Value}", new { Id = result.Value })
        : result.ToProblemResult();
});
```

**2. Global `IExceptionHandler` (in `ServiceDefaults` so ALL services share it!):**  
Catches `FluentValidation.ValidationException` (returning field-level `400` errors) and unexpected crashes (logging the real exception internally while returning a safe `500 ProblemDetails` without leaking SQL/stack traces to hackers):

```csharp
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Case 1: FluentValidation failed in MediatR Pipeline -> 400 with per-field errors
        if (exception is ValidationException validationEx)
        {
            var errors = validationEx.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).ToArray());

            var validationProblem = new HttpValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation.Error",
                Detail = "One or more validation errors occurred."
            };

            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await httpContext.Response.WriteAsJsonAsync(validationProblem, cancellationToken);
            return true;
        }

        // Case 2: Unexpected crash (DB down, NullReferenceException, etc.) -> Safe 500
        logger.LogError(exception, "Unhandled exception on {Method} {Path}",
            httpContext.Request.Method, httpContext.Request.Path);

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Server.UnexpectedError",
            Detail = "An unexpected error occurred. Please try again later."
        };

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
```
And register it once in `Program.cs` / `ServiceDefaults`:
```csharp
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
// ...
app.UseExceptionHandler();
```

---

## 3.3 Top Interview Questions on Pillar 3
1. **Q: Why use `Result<T>` instead of throwing custom `NotFoundException` or `OutOfStockException`?**  
   **A:** Exceptions are meant for *exceptional, unexpected failures* (like network/DB outages). Unwinding the call stack to build a stack trace is slow under high load, and exceptions hide possible failure modes from method signatures. `Result<T>` makes business failures explicit, type-safe, and fast, while `IExceptionHandler` catches genuinely unexpected crashes.
2. **Q: If the frontend already validates forms, why validate again with `FluentValidation` on the backend?**  
   **A:** Anyone can bypass the frontend using Postman, `curl`, or browser DevTools. Client-side validation is strictly for **UX**; server-side validation is for **security and data integrity**.
3. **Q: What HTTP status code do you return when a user tries to buy 5 items, but only 2 are in stock?**  
   **A:** **`409 Conflict`** (or `422 Unprocessable Entity`), **not** `400 Bad Request` (the JSON syntax/types were valid, it just conflicts with the current server state of the resource) and **not** `500` (the server didn't crash).

---

# Implementation Roadmap Checklist

When you are ready to build these into your repo, do them in this order (each step is small and self-contained):

- [x] **Step 1 — Error Handling & Validation (`Result<T>` + `FluentValidation` + `GlobalExceptionHandler`)**
  - Add `Result<T>` / `Error` and `GlobalExceptionHandler` (`AddProblemDetails()`).
  - Add `ValidationBehavior<,>` to MediatR registration and refactor `CreateOrderHandler` away from `catch { return null; }`.
- [x] **Step 2 — JWT Auth + Refresh Tokens**
  - Add `Role` (`"Customer"` / `"Admin"`) + `RefreshToken` entity to `User` service.
  - Build `POST /api/user/login` and `POST /api/user/refresh`.
  - Add `AddAuthentication().AddJwtBearer()` + `AddAuthorization()` in `ServiceDefaults` and replace client-supplied `UserId` with `ClaimsPrincipal` on `Cart` and `Order` endpoints.
- [ ] **Step 3 — Automated Test Suite (`tests/` folder)**
  - `ShoppingWeb.Ordering.UnitTests` (`xUnit` + `NSubstitute` + `MassTransit` TestHarness):
    - Domain tests (`Order`, `User`)
    - Handler tests (`CreateOrderHandler`)
    - Saga tests (`OrderStateMachine` happy path, COD path, stock fail, and payment timeout).
