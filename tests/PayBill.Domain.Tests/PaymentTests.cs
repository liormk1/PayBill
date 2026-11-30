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

    [Theory]
    [InlineData(PaymentStatus.Declined, false)]
    [InlineData(PaymentStatus.Declined, true)]
    [InlineData(PaymentStatus.ChargedAwaitingCore, false)]
    [InlineData(PaymentStatus.ChargedAwaitingCore, true)]
    [InlineData(PaymentStatus.Completed, false)]
    [InlineData(PaymentStatus.Completed, true)]
    public void LaterProviderOutcomesDoNotChangeAnAttempt(PaymentStatus status, bool charged)
    {
        var payment = NewPayment();
        Assert.True(payment.RecordChargeOutcome(charged: status != PaymentStatus.Declined));
        if (status == PaymentStatus.Completed)
            Assert.True(payment.ConfirmCoreUpdate());

        Assert.False(payment.RecordChargeOutcome(charged));
        Assert.Equal(status, payment.Status);
    }

    [Fact]
    public void RecordingProviderReferenceDoesNotConfirmACharge()
    {
        var payment = NewPayment();

        payment.RecordProviderSubmission("provider-reference");

        Assert.Equal("provider-reference", payment.ProviderReference);
        Assert.Equal(PaymentStatus.WaitingForProvider, payment.Status);
    }

    [Fact]
    public void CurrencyQuoteAppliesMarginBeforeRoundingMinorUnits()
    {
        Assert.Equal(3394, FxQuote.ChargeMinor(12000, 0.28m, 0.01m, MidpointRounding.AwayFromZero));
        Assert.Equal(2, FxQuote.ChargeMinor(5, 0.5m, 0m, MidpointRounding.ToEven));
        Assert.Equal(3, FxQuote.ChargeMinor(5, 0.5m, 0m, MidpointRounding.AwayFromZero));
    }

    [Theory]
    [InlineData(0, 1, 0, "sourceMinor")]
    [InlineData(-1, 1, 0, "sourceMinor")]
    [InlineData(100, 0, 0, "rate")]
    [InlineData(100, -1, 0, "rate")]
    [InlineData(100, 1, -1, "margin")]
    public void CurrencyQuoteRejectsInvalidInputs(long amount, int rate, int margin, string field)
    {
        Assert.Throws<ArgumentOutOfRangeException>(field,
            () => FxQuote.ChargeMinor(amount, rate, margin, MidpointRounding.AwayFromZero));
    }

    [Theory]
    [InlineData(MidpointRounding.ToEven, 2)]
    [InlineData(MidpointRounding.AwayFromZero, 3)]
    [InlineData(MidpointRounding.ToZero, 2)]
    [InlineData(MidpointRounding.ToNegativeInfinity, 2)]
    [InlineData(MidpointRounding.ToPositiveInfinity, 3)]
    public void CurrencyQuoteUsesTheConfiguredRoundingRule(MidpointRounding rule, long expected)
    {
        Assert.Equal(expected, FxQuote.ChargeMinor(5, 0.5m, 0m, rule));
    }

    [Fact]
    public void CurrencyQuoteRejectsAnAmountOutsideTheStorageRange()
    {
        Assert.Throws<OverflowException>(() => FxQuote.ChargeMinor(long.MaxValue, 2m, 0m, MidpointRounding.ToEven));
    }

    private static Payment NewPayment() => new()
    {
        OwnerId = "customer-a", BillId = "BILL-100", IdempotencyKey = "demo-key", Method = "card",
        AmountMinor = 12000, Currency = "ILS", InstrumentId = "card-demo-4242"
    };
}
