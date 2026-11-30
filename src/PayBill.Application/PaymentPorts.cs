using PayBill.Domain;

namespace PayBill.Application;

public sealed record PayableBill(string Id, long AmountMinor, string Currency, bool IsPayable);
public sealed record PaymentInstrument(string Id, string Method);
public sealed record StartPayment(string OwnerId, string BillId, string IdempotencyKey,
    long AmountMinor, string Currency, string InstrumentId, Guid? CheckoutId = null, Guid? QuoteId = null);

public interface ILegacyBillReader
{
    Task<PayableBill?> GetAsync(string billId, CancellationToken cancellationToken);
}

public interface IPaymentProvider
{
    PaymentInstrument? FindInstrument(string instrumentId);
    Task<string> SubmitAsync(Payment payment, CancellationToken cancellationToken);
}

public interface IPaymentStore
{
    Task<Payment?> FindByKeyAsync(string ownerId, string key, CancellationToken cancellationToken);
    Task<Payment?> FindOwnedAsync(string ownerId, Guid paymentId, CancellationToken cancellationToken);
    Task<Payment?> FindLatestOwnedAsync(string ownerId, CancellationToken cancellationToken);
    Task<ReservationResult> TryReserveAsync(Payment payment, Checkout checkout, CancellationToken cancellationToken);
    Task<Checkout?> FindCheckoutAsync(string ownerId, Guid checkoutId, CancellationToken cancellationToken);
    Task<PaymentQuote?> FindQuoteAsync(Guid checkoutId, Guid quoteId, CancellationToken cancellationToken);
    Task RecordProviderSubmissionAsync(Payment payment, CancellationToken cancellationToken);
}

public enum ReservationResult { Reserved, Conflict, Blocked, RetryLimit }

public interface ILegacyBillWriter
{
    Task MarkPaidAsync(string billId, Guid operationId, CancellationToken cancellationToken);
}
