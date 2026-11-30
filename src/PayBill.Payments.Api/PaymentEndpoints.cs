using System.Security.Claims;
using System.Text.RegularExpressions;
using Mapster;
using Microsoft.AspNetCore.Mvc;
using PayBill.Application;
using PayBill.Contracts;
using PayBill.Domain;

namespace PayBill.Payments.Api;

internal static partial class PaymentEndpoints
{
    public static void MapPayments(this WebApplication app)
    {
        var routes = app.MapGroup("/payments").RequireAuthorization("PaymentCustomer");
        routes.MapPost("", StartAsync).Produces<PaymentResponse>(202).Produces<PaymentResponse>()
            .ProducesValidationProblem().ProducesProblem(409).ProducesProblem(503);
        routes.MapGet("/{id:guid}", ReadAsync).Produces<PaymentResponse>().ProducesProblem(404);
        routes.MapGet("/current", CurrentAsync).Produces<CurrentPaymentResponse>().Produces(204).Produces(401);
    }

    private static async Task<IResult> StartAsync(ClaimsPrincipal user,
        [FromHeader(Name = "Idempotency-Key")] string[]? key, StartPaymentRequest request,
        PaymentService payments, CancellationToken ct)
    {
        var billId = request.BillId?.Trim().ToUpperInvariant();
        var currency = request.Currency?.Trim().ToUpperInvariant();
        var instrument = request.InstrumentId?.Trim().ToLowerInvariant();
        var errors = new Dictionary<string, string[]>();
        if (key is not { Length: 1 } || !IdempotencyKeyPattern().IsMatch(key[0]))
            errors["Idempotency-Key"] = ["Provide one key with 1–128 URL-safe characters."];
        if (!IsValidBillReference(billId))
            errors["billId"] = ["Provide a bill reference with 1–64 letters, digits or hyphens."];
        if (currency is not ("ILS" or "USD" or "EUR"))
            errors["currency"] = ["Select ILS, USD or EUR."];
        if (request.AmountMinor is <= 0 or > 100_000_000_000)
            errors["amountMinor"] = ["The amount in minor units must be positive and within the supported range."];
        if (instrument is null || !InstrumentPattern().IsMatch(instrument))
            errors["instrumentId"] = ["Provide a valid payment instrument ID."];
        if (errors.Count != 0)
            return Results.ValidationProblem(errors);

        var result = await payments.StartAsync(new(user.FindFirstValue("sub")!, billId!, key![0],
            request.AmountMinor, currency!, instrument!, request.CheckoutId, request.QuoteId), ct);
        if (result.Payment is not { } payment)
            return Failure(result.Failure);

        var response = payment.Adapt<PaymentResponse>();
        return result.IsReplay ? Results.Ok(response) : Results.Accepted($"/payments/{payment.Id}", response);
    }

    private static async Task<IResult> ReadAsync(Guid id, ClaimsPrincipal user, PaymentService payments, CancellationToken ct)
    {
        Payment? payment = await payments.FindAsync(user.FindFirstValue("sub")!, id, ct);
        return payment is null
            ? Results.Problem(statusCode: 404, title: "Payment not found")
            : Results.Ok(payment.Adapt<PaymentResponse>());
    }

    private static async Task<IResult> CurrentAsync(ClaimsPrincipal user, HttpResponse response, PaymentService payments,
        CancellationToken ct)
    {
        response.Headers.CacheControl = "no-store";
        var current = await payments.FindCurrentAsync(user.FindFirstValue("sub")!, ct);
        if (current is not { } result)
            return Results.NoContent();

        return Results.Ok(new CurrentPaymentResponse(result.Payment.Adapt<PaymentResponse>(),
            result.Checkout?.Adapt<CheckoutResumeDetails>(), result.Quote?.Adapt<QuoteResumeDetails>(),
            result.Payment.InstrumentId));
    }

    private static IResult Failure(StartPaymentFailure? error) => error switch
    {
        StartPaymentFailure.InvalidInstrument => Results.ValidationProblem(
            new Dictionary<string, string[]> { ["instrumentId"] = ["Unknown demo payment instrument."] }),
        StartPaymentFailure.BillNotPayable => Results.Problem(statusCode: 409, title: "Bill is not payable"),
        StartPaymentFailure.AmountMismatch => Results.Problem(statusCode: 409, title: "Amount or currency changed"),
        StartPaymentFailure.IdempotencyConflict => Results.Problem(statusCode: 409, title: "Idempotency key is already in use"),
        StartPaymentFailure.BillReserved => Results.Problem(statusCode: 409, title: "Bill already reserved"),
        StartPaymentFailure.LegacyUnavailable => Results.Problem(statusCode: 503, title: "Bill validation temporarily unavailable"),
        StartPaymentFailure.QuoteInvalid => Results.Problem(statusCode: 409, title: "A current approved quote is required"),
        StartPaymentFailure.CheckoutBlocked => Results.Problem(statusCode: 409, title: "Checkout is blocked"),
        StartPaymentFailure.RetryLimit => Results.Problem(statusCode: 409, title: "Choose another payment instrument"),
        _ => Results.Problem(statusCode: 500)
    };

    [GeneratedRegex("\\A[A-Za-z0-9_.-]{1,128}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdempotencyKeyPattern();

    [GeneratedRegex("\\A[A-Z0-9-]{1,64}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex BillPattern();

    internal static bool IsValidBillReference(string? reference) => reference is not null && BillPattern().IsMatch(reference);

    [GeneratedRegex("\\A[a-z0-9-]{1,64}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex InstrumentPattern();
}
