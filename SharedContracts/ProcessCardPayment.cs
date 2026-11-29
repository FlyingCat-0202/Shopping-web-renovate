namespace SharedContracts;

public record ProcessCardPayment(
    Guid OrderId
);

public record PaymentSuccessful(
    Guid OrderId
);

public record PaymentFailed(
    Guid OrderId
);

public record OrderPaymentTimeout(
    Guid OrderId
);

