using Microsoft.EntityFrameworkCore;
using PayBill.Application;
using PayBill.Contracts;
using PayBill.Domain;
using PayBill.Infrastructure;
using PayBill.ServiceDefaults;

namespace PayBill.Payments.Api;

internal static class ProviderOutcomeEndpoints
{
    public static void MapProviderOutcome(this WebApplication app)
    {
        app.MapPost("/internal/provider-events", ReceiveAsync).ExcludeFromDescription();
    }

    private static async Task<IResult> ReceiveAsync(HttpContext http, ProviderEvent message, PaymentDbContext db,
        PostgresPaymentStore store, ILegacyBillWriter core, IConfiguration config, CancellationToken ct)
    {
        if (!ServiceSecrets.Matches(http.Request.Headers["X-PayBill-Service-Key"], config["Internal:ServiceKey"]))
            return Results.Unauthorized();
        if (message.EventId is not { Length: > 0 and <= 128 } || message.Outcome is not ("charged" or "declined"))
            return Results.BadRequest();

        Payment? payment;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            payment = (await db.Payments.FromSql(
                $"SELECT * FROM payments WHERE \"AttemptId\" = {message.AttemptId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
            if (payment is null)
                return Results.NotFound();
            var existingEvent = await db.Audit.AsNoTracking().SingleOrDefaultAsync(a => a.ProviderEventId == message.EventId, ct);
            if (existingEvent is not null)
                return existingEvent.AttemptId == message.AttemptId ? Results.Ok() : Results.Conflict();
            if (payment.AmountMinor != message.AmountMinor || payment.Currency != message.Currency ||
                message.ProviderReference != (payment.ProviderReference ?? $"demo-{payment.AttemptId:N}"))
                return Results.Conflict();

            var previous = payment.Status.ToString();
            var changed = payment.RecordChargeOutcome(message.Outcome == "charged");
            store.AddAudit(payment.CheckoutId, payment.AttemptId,
                changed ? (message.Outcome == "charged" ? "ChargeConfirmed" : "ChargeDeclined") : "ProviderEventIgnored",
                "payment-provider", message.Outcome, message.EventId, previous, payment.Status.ToString());
            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            catch (DbUpdateException error) when (error.InnerException is Npgsql.PostgresException { SqlState: "23505" })
            {
                return Results.Conflict();
            }
            if (!changed || message.Outcome == "declined")
                return Results.Ok();
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            await core.MarkPaidAsync(payment.BillId, payment.AttemptId, deadline.Token);
            payment.ConfirmCoreUpdate();
            store.AddAudit(payment.CheckoutId, payment.AttemptId, "PaymentCompleted", "legacy-core",
                "Core acknowledged the write", previous: nameof(PaymentStatus.ChargedAwaitingCore), current: nameof(PaymentStatus.Completed));
        }
        catch (Exception error) when (error is TimeoutException or OperationCanceledException)
        {
            store.AddAudit(payment.CheckoutId, payment.AttemptId, "CoreUpdateUnconfirmed", "legacy-core",
                "No acknowledgement; no automatic write retry", current: nameof(PaymentStatus.ChargedAwaitingCore));
        }
        await db.SaveChangesAsync(CancellationToken.None);
        return Results.Ok();
    }
}
