namespace SharedContracts;

public record StockReservationSuccessful(
    Guid OrderId
);

public record StockReservationFailed(
    Guid OrderId
);

public record RestoreStockCommand(
    Guid OrderId,
    List<OrderItemDTO> Items
);
