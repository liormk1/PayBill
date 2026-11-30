using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PayBill.Contracts;
using PayBill.ServiceDefaults;

namespace PayBill.Webhooks.Api;

internal static class ProviderWebhook
{
    private const string SignatureHeader = "X-PayBill-Signature";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static void MapProviderWebhook(this WebApplication app)
    {
        app.MapPost("/webhooks/payment-provider", ReceiveAsync).Accepts<ProviderEvent>("application/json")
            .Produces(200).Produces(400).Produces(401).Produces(409).Produces(503);
        if (app.Environment.IsDevelopment())
            app.MapPost("/webhooks/demo", SendDemoAsync).RequireAuthorization("PaymentCustomer").ExcludeFromDescription();
    }

    private static async Task<IResult> ReceiveAsync(HttpRequest request, IConfiguration settings,
        IHttpClientFactory clients, ILoggerFactory logs, [FromHeader(Name = SignatureHeader)] string? signature, CancellationToken ct)
    {
        var secret = settings["Provider:WebhookKey"];
        if (string.IsNullOrEmpty(secret))
            return Results.StatusCode(503);
        if (signature is not { Length: 64 } || !signature.All(Uri.IsHexDigit))
            return Results.Unauthorized();

        var buffer = new byte[16_385];
        var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, false, ct);
        if (length == buffer.Length)
            return Results.StatusCode(413);
        var body = buffer.AsSpan(0, length);
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        if (!CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(signature)))
            return Results.Unauthorized();

        ProviderEvent? message;
        try { message = JsonSerializer.Deserialize<ProviderEvent>(body, JsonOptions); }
        catch (JsonException) { return Results.BadRequest(); }
        if (message is null || message.AttemptId == Guid.Empty || message.EventId is not { Length: > 0 and <= 128 }
            || message.Outcome is not ("charged" or "declined"))
            return Results.BadRequest();

        logs.CreateLogger("paybill.webhooks").LogInformation("Verified event {ProviderEventId} for attempt {PaymentAttemptId}",
            message.EventId, message.AttemptId);
        using var forward = new HttpRequestMessage(HttpMethod.Post, "/internal/provider-events")
        {
            Content = JsonContent.Create(message)
        };
        forward.Headers.Add("X-PayBill-Service-Key", settings["Internal:ServiceKey"] ?? "");
        try
        {
            using var response = await clients.CreateClient("payments").SendAsync(forward, ct);
            return Results.StatusCode((int)response.StatusCode);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return Results.StatusCode(503);
        }
    }

    private static async Task<IResult> SendDemoAsync(DemoOutcome request, HttpContext context, IConfiguration settings,
        IHttpClientFactory clients, CancellationToken ct)
    {
        if (request.Outcome is not ("charged" or "declined"))
            return Results.BadRequest();
        var secret = settings["Provider:WebhookKey"];
        if (string.IsNullOrEmpty(secret))
            return Results.StatusCode(503);
        using var lookup = new HttpRequestMessage(HttpMethod.Get, $"/payments/{request.PaymentId}");
        var authorization = context.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authorization) &&
            context.Request.Cookies[PaymentAuthentication.DemoSessionCookie] is { Length: > 0 } cookie)
            authorization = $"Bearer {cookie}";
        lookup.Headers.TryAddWithoutValidation("Authorization", authorization);
        using var paymentResponse = await clients.CreateClient("payments").SendAsync(lookup, ct);
        if (!paymentResponse.IsSuccessStatusCode)
            return Results.StatusCode((int)paymentResponse.StatusCode);
        var payment = await paymentResponse.Content.ReadFromJsonAsync<PaymentResponse>(ct);
        if (payment is null)
            return Results.StatusCode(502);
        var message = new ProviderEvent($"{payment.AttemptId:N}-{request.Outcome}", payment.AttemptId,
            $"demo-{payment.AttemptId:N}", payment.AmountMinor, payment.Currency, request.Outcome);
        var body = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
        using var callback = new HttpRequestMessage(HttpMethod.Post,
            $"http://127.0.0.1:{context.Connection.LocalPort}/webhooks/payment-provider")
        {
            Content = new ByteArrayContent(body)
        };
        callback.Content.Headers.ContentType = new("application/json");
        callback.Headers.Add(SignatureHeader, Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body)));
        using var response = await clients.CreateClient("webhook-demo").SendAsync(callback, ct);
        return Results.StatusCode((int)response.StatusCode);
    }

    private sealed record DemoOutcome(Guid PaymentId, string Outcome);
}
