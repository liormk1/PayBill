using PayBill.Domain;
using Xunit;

namespace PayBill.Domain.Tests;

public sealed class PaymentTests
{
    [Fact]
    public void CompletionRequiresBothChargeAndCoreAcknowledgement()
    {
        var payment = NewPayment();
        Assert.False(payment.ConfirmCoreUpdate());
        Assert.True(payment.RecordChargeOutcome(charged: true));
        Assert.Equal(PaymentStatus.ChargedAwaitingCore, payment.Status);
        Assert.False(payment.RecordChargeOutcome(charged: false));
        Assert.True(payment.ConfirmCoreUpdate());
        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.False(payment.ConfirmCoreUpdate());
    }

    [Fact]
    public void FinalDeclineDoesNotReopenAnAttempt()
    {
        var payment = NewPayment();
        Assert.True(payment.RecordChargeOutcome(charged: false));
        Assert.False(payment.RecordChargeOutcome(charged: true));
        Assert.False(payment.ConfirmCoreUpdate());
        Assert.Equal(PaymentStatus.Declined, payment.Status);
    }

    [Fact]
    public void CurrencyQuoteAppliesMarginBeforeRoundingMinorUnits()
    {
        Assert.Equal(3394, FxQuote.ChargeMinor(12000, 0.28m, 0.01m, MidpointRounding.AwayFromZero));
        Assert.Equal(2, FxQuote.ChargeMinor(5, 0.5m, 0m, MidpointRounding.ToEven));
        Assert.Equal(3, FxQuote.ChargeMinor(5, 0.5m, 0m, MidpointRounding.AwayFromZero));
    }

    private static Payment NewPayment() => new()
    {
        OwnerId = "customer-a", BillId = "BILL-100", IdempotencyKey = "demo-key", Method = "card",
        AmountMinor = 12000, Currency = "ILS", InstrumentId = "card-demo-4242"
    };
}
