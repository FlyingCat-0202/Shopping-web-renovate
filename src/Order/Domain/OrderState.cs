using MassTransit;
using SharedContracts;

namespace ShoppingWeb.Ordering.Domain;

public class OrderState : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }
    public string CurrentState { get; set; } = null!;

    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime Updated { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public bool Paid { get; set; }

    public List<OrderItemDTO> Items { get; set; } = new();

    public Guid? PaymentTimeoutTokenId { get; set; }

    public byte[]? RowVersion { get; set; }
}
