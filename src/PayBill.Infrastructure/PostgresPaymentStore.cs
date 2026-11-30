using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using PayBill.Application;
using PayBill.Domain;

namespace PayBill.Infrastructure;

public sealed class PostgresPaymentStore(PaymentDbContext db) : IPaymentStore
{
    public Task<Payment?> FindByKeyAsync(string ownerId, string key, CancellationToken ct) =>
        db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.OwnerId == ownerId && p.IdempotencyKey == key, ct);

    public Task<Payment?> FindOwnedAsync(string ownerId, Guid paymentId, CancellationToken ct) =>
        db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.OwnerId == ownerId && p.Id == paymentId, ct);

    public Task<Payment?> FindLatestOwnedAsync(string ownerId, CancellationToken ct) =>
        db.Payments.AsNoTracking().Where(p => p.OwnerId == ownerId)
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).FirstOrDefaultAsync(ct);

    public Task<Checkout?> FindCheckoutAsync(string ownerId, Guid checkoutId, CancellationToken ct) =>
        db.Checkouts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == checkoutId && c.OwnerId == ownerId, ct);

    public Task<PaymentQuote?> FindQuoteAsync(Guid checkoutId, Guid quoteId, CancellationToken ct) =>
        db.Quotes.AsNoTracking().SingleOrDefaultAsync(q => q.CheckoutId == checkoutId && q.Id == quoteId, ct);

    public async Task<ReservationResult> TryReserveAsync(Payment p, Checkout checkout, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var current = await LockCheckoutAsync(checkout.Id, ct);
        if (p.QuoteId is null)
            db.Checkouts.Add(checkout);
        else if (current is null || current.BlockedAt is not null)
            return ReservationResult.Blocked;

        var declines = await db.Payments.CountAsync(a => a.CheckoutId == checkout.Id &&
            a.InstrumentId == p.InstrumentId && a.Status == PaymentStatus.Declined, ct);
        if (declines >= 3)
            return ReservationResult.RetryLimit;

        var rows = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO payments ("Id", "AttemptId", "CheckoutId", "OwnerId", "BillId", "IdempotencyKey",
                "AmountMinor", "Currency", "InstrumentId", "Method", "Status", "CreatedAt", "QuoteId")
            VALUES ({p.Id}, {p.AttemptId}, {p.CheckoutId}, {p.OwnerId}, {p.BillId}, {p.IdempotencyKey},
                {p.AmountMinor}, {p.Currency}, {p.InstrumentId}, {p.Method}, {p.Status.ToString()}, {p.CreatedAt}, {p.QuoteId})
            ON CONFLICT DO NOTHING
            """, ct);
        if (rows != 1)
            return ReservationResult.Conflict;

        AddAudit(p.CheckoutId, p.AttemptId, "PaymentStarted", p.OwnerId, "Reservation committed", current: p.Status.ToString());
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ReservationResult.Reserved;
    }

    public async Task<Checkout?> LockCheckoutAsync(Guid id, CancellationToken ct) =>
        (await db.Checkouts.FromSql($"SELECT * FROM checkouts WHERE \"Id\" = {id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();

    public void AddAudit(Guid checkoutId, Guid? attemptId, string kind, string actor, string reason,
        string? eventId = null, string? previous = null, string? current = null) =>
        db.Audit.Add(new PaymentAudit
        {
            CheckoutId = checkoutId, AttemptId = attemptId, Event = kind, Actor = actor, Reason = reason,
            ProviderEventId = eventId, PreviousStatus = previous, CurrentStatus = current,
            TraceId = Activity.Current?.TraceId.ToString()
        });

    public async Task RecordProviderSubmissionAsync(Payment payment, CancellationToken ct)
    {
        await db.Payments.Where(p => p.AttemptId == payment.AttemptId && p.ProviderReference == null)
            .ExecuteUpdateAsync(update => update.SetProperty(p => p.ProviderReference, payment.ProviderReference), ct);
    }
}
