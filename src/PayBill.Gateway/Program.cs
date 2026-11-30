using PayBill.ServiceDefaults;
using Yarp.ReverseProxy.Configuration;
using System.Text.Json;

const string serviceName = "paybill.gateway";
var builder = WebApplication.CreateBuilder(args);
builder.AddPayBillDefaults(serviceName);
builder.Services.AddHttpClient("operations", client =>
    client.BaseAddress = new Uri(builder.Configuration["Services:operations"] ?? "http://127.0.0.1:5103"));

RouteConfig Route(string id, string cluster, string path) =>
    new() { RouteId = id, ClusterId = cluster, Match = new() { Path = path } };

ClusterConfig Cluster(string id, string localAddress) => new()
{
    ClusterId = id,
    Destinations = new Dictionary<string, DestinationConfig>
    {
        ["primary"] = new() { Address = builder.Configuration[$"Services:{id}"] ?? localAddress }
    }
};

builder.Services.AddReverseProxy().LoadFromMemory(
    [
        Route("payments", "payments", "/payments/{**path}"),
        Route("checkouts", "payments", "/checkouts/{**path}"),
        Route("provider-webhook", "webhooks", "/webhooks/payment-provider"),
        ..(builder.Environment.IsDevelopment()
            ? new[] { Route("demo-token", "payments", "/_dev/tokens/{identity}"), Route("demo-session", "payments", "/_dev/session/{identity}"), Route("demo-provider", "webhooks", "/webhooks/demo") }
            : []),
        Route("operations", "operations", "/operations/{**path}"),
        Route("web", "web", "/{**path}") with { Order = 100 }
    ],
    [
        Cluster("payments", "http://127.0.0.1:5101"),
        Cluster("webhooks", "http://127.0.0.1:5102"),
        Cluster("operations", "http://127.0.0.1:5103"),
        Cluster("web", "http://127.0.0.1:3000")
    ]);

var app = builder.Build();
app.MapPayBillDefaults(serviceName);
app.MapGet("/operations-dashboard", async (HttpContext context, IHttpClientFactory clients, CancellationToken ct) =>
{
    var client = clients.CreateClient("operations");
    var payments = ReadOperationsAsync(client, "/operations/payments", context, ct);
    var summary = ReadOperationsAsync(client, "/operations/summary", context, ct);
    await Task.WhenAll(payments, summary);
    var list = await payments;
    if (list.Status != 200)
        return Results.StatusCode(list.Status);
    var totals = await summary;
    return Results.Ok(new { payments = list.Body, summary = totals.Status == 200 ? totals.Body : null });
});
app.MapReverseProxy();
app.Run();

static async Task<(int Status, JsonElement? Body)> ReadOperationsAsync(HttpClient client, string path,
    HttpContext context, CancellationToken ct)
{
    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
    deadline.CancelAfter(TimeSpan.FromSeconds(3));
    using var request = new HttpRequestMessage(HttpMethod.Get, path + context.Request.QueryString);
    request.Headers.TryAddWithoutValidation("Authorization", context.Request.Headers.Authorization.ToString());
    try
    {
        using var response = await client.SendAsync(request, deadline.Token);
        return ((int)response.StatusCode, response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<JsonElement>(deadline.Token)
            : null);
    }
    catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException)
    {
        return (503, null);
    }
}
