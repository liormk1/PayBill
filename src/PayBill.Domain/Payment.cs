namespace PayBill.Domain;

public enum PaymentStatus
{
    WaitingForProvider,
    Declined,
    ChargedAwaitingCore,
    Completed
}

public sealed class Payment
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid AttemptId { get; init; } = Guid.NewGuid();
    public Guid CheckoutId { get; init; } = Guid.NewGuid();
    public required string OwnerId { get; init; }
    public required string BillId { get; init; }
    public required string IdempotencyKey { get; init; }
    public required long AmountMinor { get; init; }
    public required string Currency { get; init; }
    public required string InstrumentId { get; init; }
    public required string Method { get; init; }
    public Guid? QuoteId { get; init; }
    public string? ProviderReference { get; private set; }
    public PaymentStatus Status { get; private set; } = PaymentStatus.WaitingForProvider;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public void RecordProviderSubmission(string reference) => ProviderReference = reference;

    public bool RecordChargeOutcome(bool charged)
    {
        if (Status != PaymentStatus.WaitingForProvider)
            return false;

        Status = charged ? PaymentStatus.ChargedAwaitingCore : PaymentStatus.Declined;
        return true;
    }

    public bool ConfirmCoreUpdate()
    {
        if (Status != PaymentStatus.ChargedAwaitingCore)
            return false;

        Status = PaymentStatus.Completed;
        return true;
    }
}

public sealed class Checkout
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string OwnerId { get; init; }
    public required string BillId { get; init; }
    public required long BillAmountMinor { get; init; }
    public required string BillCurrency { get; init; }
    public DateTimeOffset? BlockedAt { get; set; }
    public string? BlockReason { get; set; }
}

public sealed class PaymentQuote
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid CheckoutId { get; init; }
    public required string Currency { get; init; }
    public required long AmountMinor { get; init; }
    public required decimal BaseRate { get; init; }
    public required decimal Margin { get; init; }
    public required string Rounding { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
}

public sealed class PaymentAudit
{
    public long Id { get; init; }
    public required Guid CheckoutId { get; init; }
    public Guid? AttemptId { get; init; }
    public required string Event { get; init; }
    public required string Actor { get; init; }
    public required string Reason { get; init; }
    public string? ProviderEventId { get; init; }
    public string? PreviousStatus { get; init; }
    public string? CurrentStatus { get; init; }
    public string? TraceId { get; init; }
    public DateTimeOffset At { get; init; } = DateTimeOffset.UtcNow;
}
