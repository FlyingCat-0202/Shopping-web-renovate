using ShoppingWeb.Ordering.Domain;
using Xunit;

namespace ShoppingWeb.Ordering.UnitTests;

public class OrderDomainTests
{
    [Fact]
    public void Create_WithEmptyUserId_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Order.Create(Guid.Empty, 100m));
    }

    [Fact]
    public void Paid_WhenCalled_SetsIsPaidToTrue()
    {
        var order = Order.Create(Guid.NewGuid(), 100m);

        order.Paid();

        Assert.True(order.IsPaid);
    }

    [Fact]
    public void Update_WhenOrderIsCancelled_ThrowsInvalidOperationException()
    {
        var order = Order.Create(Guid.NewGuid(), 100m);
        order.ChangeStatus(OrderStatus.Cancelled);

        Assert.Throws<InvalidOperationException>(() => order.Update(null, 200m, null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void AddDetail_WithNonPositiveQuantity_ThrowsArgumentException(int invalidQty)
    {
        var order = Order.Create(Guid.NewGuid(), 100m);

        Assert.ThrowsAny<ArgumentException>(() =>
            order.AddDetail(Guid.NewGuid(), "Mechanical Keyboard", invalidQty, 50m));
    }
}
