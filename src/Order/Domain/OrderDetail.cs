using System.Runtime.CompilerServices;

namespace ShoppingWeb.Ordering.Domain;

public class OrderDetail
{
    public Guid OrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public bool IsActive { get; private set; }
    public Order Order { get; private set; } = null!;

    private OrderDetail() { }

    public static OrderDetail CreateOrderDetail(Guid odId, Guid productId, string productName, int quantity, decimal unitPrice)
    {
        if (quantity < 0 || unitPrice < 0)
        {
            throw new ArgumentException();
        }

        return new OrderDetail
        {
            OrderId = odId,
            ProductId = productId,
            ProductName = productName,
            Quantity = quantity,
            UnitPrice = unitPrice,
            IsActive = true
        };
    }

    public void DeleteOrderDetail()
    {
        IsActive = false;
    }
}
