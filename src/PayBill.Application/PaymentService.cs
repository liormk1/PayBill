using PayBill.Domain;

namespace PayBill.Application;

public enum StartPaymentFailure
{
    InvalidInstrument,
    BillNotPayable,
    AmountMismatch,
    IdempotencyConflict,
    BillReserved,
    LegacyUnavailable,
    QuoteInvalid,
    CheckoutBlocked,
    RetryLimit
}

public sealed record StartPaymentResult(Payment? Payment = null, bool IsReplay = false,
    StartPaymentFailure? Failure = null);

public sealed class PaymentService(IPaymentStore store, ILegacyBillReader bills, IPaymentProvider provider)
{
    public Task<Payment?> FindAsync(string ownerId, Guid paymentId, CancellationToken ct) =>
        store.FindOwnedAsync(ownerId, paymentId, ct);

    public async Task<(Payment Payment, Checkout? Checkout, PaymentQuote? Quote)?> FindCurrentAsync(
        string ownerId, CancellationToken ct)
    {
        var payment = await store.FindLatestOwnedAsync(ownerId, ct);
        if (payment is null) return null;

        var checkout = await store.FindCheckoutAsync(ownerId, payment.CheckoutId, ct);
        var quote = checkout is not null && payment.QuoteId is { } quoteId
            ? await store.FindQuoteAsync(checkout.Id, quoteId, ct)
            : null;
        return (payment, checkout, quote);
    }

    public async Task<StartPaymentResult> StartAsync(StartPayment request, CancellationToken ct)
    {
        var existing = await store.FindByKeyAsync(request.OwnerId, request.IdempotencyKey, ct);
        if (existing is not null)
            return ReplayOrConflict(existing, request);

        var instrument = provider.FindInstrument(request.InstrumentId);
        if (instrument is null)
            return new(Failure: StartPaymentFailure.InvalidInstrument);

        PayableBill? bill;
        try
        {
            bill = await bills.GetAsync(request.BillId, ct);
        }
        catch (TimeoutException)
        {
            return new(Failure: StartPaymentFailure.LegacyUnavailable);
        }

        if (bill is null || !bill.IsPayable)
            return new(Failure: StartPaymentFailure.BillNotPayable);

        var checkout = request.CheckoutId is { } checkoutId
            ? await store.FindCheckoutAsync(request.OwnerId, checkoutId, ct)
            : new Checkout { OwnerId = request.OwnerId, BillId = bill.Id, BillAmountMinor = bill.AmountMinor, BillCurrency = bill.Currency };
        if (checkout is null || checkout.BillId != bill.Id)
            return new(Failure: StartPaymentFailure.QuoteInvalid);
        if (checkout.BillAmountMinor != bill.AmountMinor || checkout.BillCurrency != bill.Currency)
            return new(Failure: StartPaymentFailure.AmountMismatch);
        if (request.CheckoutId is not null)
        {
            var quote = request.QuoteId is { } quoteId ? await store.FindQuoteAsync(checkout.Id, quoteId, ct) : null;
            if (quote is null || quote.ExpiresAt <= DateTimeOffset.UtcNow ||
                quote.AmountMinor != request.AmountMinor || quote.Currency != request.Currency)
                return new(Failure: StartPaymentFailure.QuoteInvalid);
        }
        else if (request.QuoteId is not null || bill.AmountMinor != request.AmountMinor || bill.Currency != request.Currency)
            return new(Failure: StartPaymentFailure.AmountMismatch);

        var payment = new Payment
        {
            OwnerId = request.OwnerId,
            CheckoutId = checkout.Id,
            QuoteId = request.QuoteId,
            BillId = bill.Id,
            IdempotencyKey = request.IdempotencyKey,
            AmountMinor = request.AmountMinor,
            Currency = request.Currency,
            InstrumentId = instrument.Id,
            Method = instrument.Method
        };

        // PostgreSQL commits the reservation before contacting the provider.
        var reservation = await store.TryReserveAsync(payment, checkout, ct);
        if (reservation != ReservationResult.Reserved)
        {
            existing = await store.FindByKeyAsync(request.OwnerId, request.IdempotencyKey, ct);
            if (existing is not null)
                return ReplayOrConflict(existing, request);
            return new(Failure: reservation switch
            {
                ReservationResult.Blocked => StartPaymentFailure.CheckoutBlocked,
                ReservationResult.RetryLimit => StartPaymentFailure.RetryLimit,
                _ => StartPaymentFailure.BillReserved
            });
        }

        try
        {
            // A disconnected caller cannot undo or reissue a reserved payment.
            using var submissionDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            payment.RecordProviderSubmission(await provider.SubmitAsync(payment, submissionDeadline.Token));
            await store.RecordProviderSubmissionAsync(payment, submissionDeadline.Token);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            // The outcome is uncertain. Await reconciliation or an authenticated provider callback.
        }

        return new(Payment: payment);
    }

    private static StartPaymentResult ReplayOrConflict(Payment payment, StartPayment request) =>
        payment.BillId == request.BillId && payment.AmountMinor == request.AmountMinor &&
        payment.Currency == request.Currency && payment.InstrumentId == request.InstrumentId &&
        payment.QuoteId == request.QuoteId && (request.CheckoutId is null || payment.CheckoutId == request.CheckoutId)
            ? new(Payment: payment, IsReplay: true)
            : new(Failure: StartPaymentFailure.IdempotencyConflict);
}
