namespace SharedContracts;

public record OrderItemDTO(
    Guid ProductId,
    int Quantity
);

public enum PaymentMethod
{
    CreditCard = 0,
    COD = 1
}

public record OrderCreatedEvent(
    Guid OrderId,
    Guid UserId,
    DateTime CreatedAt,
    List<OrderItemDTO> items,
    PaymentMethod PaymentMethod
);

public record OrderCompletedEvent(
    Guid OrderId,
    Guid UserId,
    bool IsPaid = false,
    List<Guid>? PurchasedProductIds = null
);

public record OrderCancelledEvent(
    Guid OrderId,
    string Reason
);
