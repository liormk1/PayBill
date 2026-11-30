using PayBill.ServiceDefaults;
using PayBill.Webhooks.Api;

const string serviceName = "paybill.webhooks";
var builder = WebApplication.CreateBuilder(args);
builder.AddPayBillDefaults(serviceName);
builder.AddPaymentAuthentication();
builder.Services.AddHttpClient("payments", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Services:payments"] ?? "http://127.0.0.1:5101");
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient("webhook-demo");

var app = builder.Build();
app.MapPayBillDefaults(serviceName);
app.UseAuthentication();
app.UseAuthorization();
app.MapProviderWebhook();
app.Run();
