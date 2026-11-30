using Microsoft.Extensions.Logging;
using PayBill.Application;
using PayBill.Domain;

namespace PayBill.Infrastructure;

public sealed class DemoLegacyBillReader : ILegacyBillReader
{
    public async Task<PayableBill?> GetAsync(string billId, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadOnceAsync(billId, isRetry: false, cancellationToken);
        }
        catch (TimeoutException)
        {
            return await ReadOnceAsync(billId, isRetry: true, cancellationToken);
        }
    }

    private static async Task<PayableBill?> ReadOnceAsync(string billId, bool isRetry, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMilliseconds(400));
        try
        {
            var timesOut = billId == "BILL-UNAVAILABLE" || (billId == "BILL-RECOVERABLE" && !isRetry);
            await Task.Delay(timesOut ? Timeout.Infinite : 40, deadline.Token);
            if (billId == "BILL-CLOSED")
                return new(billId, 12_000, "ILS", false);

            // BILL-100 through BILL-999 are repeatable fixtures for local demos.
            var isNumberedBill = billId.Length == 8 && billId.StartsWith("BILL-", StringComparison.Ordinal)
                && int.TryParse(billId.AsSpan(5), out var number) && number is >= 100 and <= 999;
            var isSmokeBill = billId.StartsWith("BILL-DEMO-", StringComparison.Ordinal)
                && Guid.TryParseExact(billId.AsSpan(10), "N", out _);
            var isSlowBill = billId.StartsWith("BILL-SLOW-", StringComparison.Ordinal)
                && Guid.TryParseExact(billId.AsSpan(10), "N", out _);
            return isNumberedBill || isSmokeBill || isSlowBill || billId == "BILL-RECOVERABLE"
                ? new(billId, 12_000, "ILS", true)
                : null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The demo core did not reply before the configured deadline.");
        }
    }
}

public sealed class DemoPaymentProvider(ILogger<DemoPaymentProvider> logger) : IPaymentProvider
{
    public PaymentInstrument? FindInstrument(string instrumentId) => instrumentId switch
    {
        "card-demo-4242" => new(instrumentId, "card"),
        "wallet-demo-01" => new(instrumentId, "wallet"),
        _ => null
    };

    public Task<string> SubmitAsync(Payment payment, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Demo provider submission accepted for payment {PaymentId} attempt {PaymentAttemptId}",
            payment.Id, payment.AttemptId);
        return Task.FromResult($"demo-{payment.AttemptId:N}");
    }
}
