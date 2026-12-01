namespace PayBill.Contracts;

public sealed record StartPaymentRequest(string BillId, long AmountMinor, string Currency, string InstrumentId,
    Guid? CheckoutId = null, Guid? QuoteId = null);

public sealed record PaymentResponse(Guid Id, Guid AttemptId, Guid CheckoutId, string BillId,
    long AmountMinor, string Currency, string Method, string Status, DateTimeOffset CreatedAt);

public sealed record CheckoutResumeDetails(Guid Id, string BillId, long BillAmountMinor, string BillCurrency);
public sealed record QuoteResumeDetails(Guid Id, string Currency, long AmountMinor, decimal BaseRate,
    decimal Margin, string Rounding, DateTimeOffset ExpiresAt);
public sealed record CurrentPaymentResponse(PaymentResponse Payment, CheckoutResumeDetails? Checkout,
    QuoteResumeDetails? Quote, string Instrument);

public sealed record ProviderEvent(string EventId, Guid AttemptId, string ProviderReference,
    long AmountMinor, string Currency, string Outcome);

public sealed record CreateCheckoutRequest(string BillId);
public sealed record QuoteRequest(string Currency);
public sealed record QuoteResponse(Guid Id, Guid CheckoutId, string Currency, long AmountMinor,
    decimal BaseRate, decimal Margin, string Rounding, DateTimeOffset ExpiresAt);
public sealed record BlockCheckoutRequest(string Reason);
