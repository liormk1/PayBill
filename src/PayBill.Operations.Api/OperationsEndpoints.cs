using Microsoft.EntityFrameworkCore;
using PayBill.Contracts;
using PayBill.Domain;
using PayBill.Infrastructure;

namespace PayBill.Operations.Api;

internal static class OperationsEndpoints
{
    public static void MapOperations(this WebApplication app)
    {
        var routes = app.MapGroup("/operations").RequireAuthorization("PaymentsOperator");
        routes.MapGet("/payments", ListAsync).Produces(400);
        routes.MapGet("/summary", SummaryAsync).Produces(400);
        routes.MapGet("/checkouts/{id:guid}", DetailsAsync);
        routes.MapPost("/checkouts/{id:guid}/block", BlockAsync);
    }

    private static async Task<IResult> ListAsync([AsParameters] Filters filters, PaymentDbContext db, CancellationToken ct)
    {
        if (!TryFilter(filters, db, out var query))
            return Results.BadRequest();
        var rows = await query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Take(100).ToListAsync(ct);
        var ids = rows.Select(p => p.CheckoutId).Distinct().ToArray();
        var checkouts = await db.Checkouts.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        return Results.Ok(rows.Select(p => new
        {
            p.Id, p.CheckoutId, p.BillId, p.AttemptId, p.AmountMinor, p.Currency, p.Method, p.CreatedAt,
            Status = p.Status.ToString(), Blocked = checkouts.GetValueOrDefault(p.CheckoutId)?.BlockedAt is not null
        }));
    }

    private static async Task<IResult> SummaryAsync([AsParameters] Filters filters, PaymentDbContext db, CancellationToken ct)
    {
        if (!TryFilter(filters, db, out var query))
            return Results.BadRequest();
        var counts = await query.GroupBy(p => p.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        return Results.Ok(counts.ToDictionary(row => row.Status.ToString(), row => row.Count));
    }

    private static async Task<IResult> DetailsAsync(Guid id, PaymentDbContext db, CancellationToken ct)
    {
        var checkout = await db.Checkouts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        if (checkout is null)
            return Results.NotFound();
        var attempts = await db.Payments.AsNoTracking().Where(p => p.CheckoutId == id).OrderByDescending(p => p.CreatedAt)
            .Take(100).Select(p => new
            {
                p.Id, p.AttemptId, p.Method, p.AmountMinor, p.Currency, p.ProviderReference, p.CreatedAt, Status = p.Status.ToString()
            }).ToListAsync(ct);
        var timeline = await db.Audit.AsNoTracking().Where(a => a.CheckoutId == id)
            .OrderByDescending(a => a.Id).Take(100).ToListAsync(ct);
        return Results.Ok(new { checkout, attempts, timeline });
    }

    private static async Task<IResult> BlockAsync(Guid id, BlockCheckoutRequest request, HttpContext http,
        IHttpClientFactory clients, CancellationToken ct)
    {
        using var command = new HttpRequestMessage(HttpMethod.Post, $"/internal/operations/{id}/block")
        {
            Content = JsonContent.Create(request)
        };
        command.Headers.TryAddWithoutValidation("Authorization", http.Request.Headers.Authorization.ToString());
        using var result = await clients.CreateClient("payments").SendAsync(command, ct);
        return Results.StatusCode((int)result.StatusCode);
    }

    private static bool TryFilter(Filters f, PaymentDbContext db, out IQueryable<Payment> query)
    {
        query = db.Payments.AsNoTracking();
        if (f.Search is { Length: > 64 } || f.From > f.To || f.Method is not (null or "card" or "wallet")
            || f.Sort is not (null or "createdAt"))
            return false;
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var search = f.Search.Trim().ToUpperInvariant();
            query = Guid.TryParse(search, out var id)
                ? query.Where(p => p.Id == id || p.CheckoutId == id || p.AttemptId == id)
                : query.Where(p => p.BillId.Contains(search));
        }
        if (f.Method is not null)
            query = query.Where(p => p.Method == f.Method);
        if (f.Status is not null)
        {
            if (!Enum.TryParse<PaymentStatus>(f.Status, out var status) || !Enum.IsDefined(status) || status.ToString() != f.Status)
                return false;
            query = query.Where(p => p.Status == status);
        }
        if (f.From is { } from)
            query = query.Where(p => p.CreatedAt >= from.ToUniversalTime());
        if (f.To is { } to)
            query = query.Where(p => p.CreatedAt < to.ToUniversalTime());
        return true;
    }

    private sealed record Filters(string? Search, string? Status, string? Method, DateTimeOffset? From, DateTimeOffset? To,
        string? Sort);
}
