namespace ShoppingWeb.Ordering.Domain;

public enum OrderStatus
{
    Pending = 0,
    Paid = 1,
    OnDelivery = 2,
    Shipped = 3,
    Processing = 4,
    Cancelled = 5,
    Deleted = 6,
    RefundRequest = 7,
    Refunded = 8,
    Received = 9,
    AwaitingPickup = 10
}

public class Order
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public decimal Total { get; private set; }
    public OrderStatus Status { get; private set; }
    public List<OrderDetail> OrderDetails { get; private set; } = new();
    public bool IsPaid { get; private set; } = false;

    private Order() { }

    public static Order Create(Guid userId, decimal total = 0)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        }

        return new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
            Total = total < 0 ? 0 : total,
            Status = OrderStatus.Pending
        };
    }

    public void ChangeStatus(OrderStatus ods)
    {
        Status = ods;
    }

    public void Update(DateTime? createdAt, decimal? total, OrderStatus? status)
    {
        if (Status == OrderStatus.Cancelled || Status == OrderStatus.Deleted)
        {
            throw new InvalidOperationException($"Cannot modify an order that has already been {Status}.");
        }

        if (total.HasValue)
        {
            if (total.Value < 0)
            {
                throw new ArgumentException("Order total cannot be negative.", nameof(total));
            }

            Total = total.Value;
        }

        if (status.HasValue)
        {
            ChangeStatus(status.Value);
        }

        if (createdAt.HasValue && createdAt.Value != default)
        {
            CreatedAt = createdAt.Value;
        }
    }

    public void Paid()
    {
        IsPaid = true;
    }

    public void AddDetail(Guid productId, string productName, int quantity, decimal unitPrice)
    {
        var detail = OrderDetail.CreateOrderDetail(Id, productId, productName, quantity, unitPrice);
        OrderDetails.Add(detail);
    }
}
