namespace PayBill.Contracts;

public sealed record StartPaymentRequest(string BillId, long AmountMinor, string Currency, string InstrumentId,
    Guid? CheckoutId = null, Guid? QuoteId = null);

public sealed record PaymentResponse(Guid Id, Guid AttemptId, Guid CheckoutId, string BillId,
    long AmountMinor, string Currency, string Method, string Status, DateTimeOffset CreatedAt);

public sealed record ProviderEvent(string EventId, Guid AttemptId, string ProviderReference,
    long AmountMinor, string Currency, string Outcome);

public sealed record CreateCheckoutRequest(string BillId);
public sealed record QuoteRequest(string Currency);
public sealed record BlockCheckoutRequest(string Reason);
