using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PayBill.Application;
using PayBill.Contracts;
using PayBill.Domain;
using PayBill.Infrastructure;

namespace PayBill.Payments.Api;

internal static class CheckoutEndpoints
{
    public static void MapCheckouts(this WebApplication app)
    {
        var routes = app.MapGroup("/checkouts").RequireAuthorization("PaymentCustomer");
        routes.MapPost("", CreateAsync).Produces<CheckoutResumeDetails>().ProducesValidationProblem().ProducesProblem(409)
            .ProducesProblem(503);
        routes.MapPost("/{id:guid}/quotes", QuoteAsync).Produces<QuoteResponse>()
            .Produces(400).Produces(404).Produces(409);
        app.MapPost("/internal/operations/{id:guid}/block", BlockAsync)
            .RequireAuthorization("PaymentsOperator").ExcludeFromDescription();
    }

    private static async Task<IResult> CreateAsync(CreateCheckoutRequest request, ClaimsPrincipal user,
        ILegacyBillReader bills, PaymentDbContext db, CancellationToken ct)
    {
        var reference = request.BillId?.Trim().ToUpperInvariant();
        if (!PaymentEndpoints.IsValidBillReference(reference))
            return Results.ValidationProblem(new Dictionary<string, string[]>
                { ["billId"] = ["Provide a bill reference with 1–64 letters, digits or hyphens."] });
        PayableBill? bill;
        try { bill = await bills.GetAsync(reference!, ct); }
        catch (TimeoutException) { return Results.Problem(statusCode: 503, title: "Bill validation temporarily unavailable"); }
        if (bill is null || !bill.IsPayable)
            return Results.Problem(statusCode: 409, title: "Bill is not payable");
        var checkout = new Checkout
        {
            OwnerId = user.FindFirstValue("sub")!, BillId = bill.Id,
            BillAmountMinor = bill.AmountMinor, BillCurrency = bill.Currency
        };
        db.Checkouts.Add(checkout);
        await db.SaveChangesAsync(ct);
        return Results.Ok(new CheckoutResumeDetails(checkout.Id, checkout.BillId, checkout.BillAmountMinor,
            checkout.BillCurrency));
    }

    private static async Task<IResult> QuoteAsync(Guid id, QuoteRequest request, ClaimsPrincipal user,
        PaymentDbContext db, IConfiguration config, CancellationToken ct)
    {
        var owner = user.FindFirstValue("sub");
        var checkout = await db.Checkouts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && c.OwnerId == owner, ct);
        if (checkout is null)
            return Results.NotFound();
        if (checkout.BlockedAt is not null)
            return Results.Conflict();
        var currency = request.Currency?.Trim().ToUpperInvariant();
        if (currency is not ("ILS" or "USD" or "EUR"))
            return Results.BadRequest();
        var rate = currency switch
        {
            "USD" => config.GetValue("Quotes:UsdRate", 0.28m),
            "EUR" => config.GetValue("Quotes:EurRate", 0.25m),
            _ => 1m
        };
        var margin = currency == checkout.BillCurrency ? 0m : config.GetValue("Quotes:Margin", 0.01m);
        var rounding = config.GetValue("Quotes:Rounding", MidpointRounding.AwayFromZero);
        var quote = new PaymentQuote
        {
            CheckoutId = id, Currency = currency, BaseRate = rate, Margin = margin, Rounding = rounding.ToString(),
            AmountMinor = FxQuote.ChargeMinor(checkout.BillAmountMinor, rate, margin, rounding),
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15)
        };
        db.Quotes.Add(quote);
        await db.SaveChangesAsync(ct);
        return Results.Ok(new QuoteResponse(quote.Id, quote.CheckoutId, quote.Currency, quote.AmountMinor,
            quote.BaseRate, quote.Margin, quote.Rounding, quote.ExpiresAt));
    }

    private static async Task<IResult> BlockAsync(Guid id, BlockCheckoutRequest request, ClaimsPrincipal user,
        PaymentDbContext db, PostgresPaymentStore store, CancellationToken ct)
    {
        var reason = request.Reason?.Trim();
        if (reason is not { Length: > 0 and <= 240 })
            return Results.BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var checkout = await store.LockCheckoutAsync(id, ct);
        if (checkout is null)
            return Results.NotFound();
        if (checkout.BlockedAt is null)
        {
            checkout.BlockedAt = DateTimeOffset.UtcNow;
            checkout.BlockReason = reason;
            store.AddAudit(id, null, "CheckoutBlocked", user.FindFirstValue("sub") ?? "operator", reason);
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return Results.NoContent();
    }
}
