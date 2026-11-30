using PayBill.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PayBill.Infrastructure;
using PayBill.Operations.Api;

const string serviceName = "paybill.operations";
var builder = WebApplication.CreateBuilder(args);
builder.AddPayBillDefaults(serviceName, requiresPostgres: true);
builder.AddPaymentAuthentication();
builder.Services.AddDbContext<PaymentDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<NpgsqlDataSource>()));
builder.Services.AddHttpClient("payments", client =>
    client.BaseAddress = new Uri(builder.Configuration["Services:payments"] ?? "http://127.0.0.1:5101"));

var app = builder.Build();
app.MapPayBillDefaults(serviceName);
app.UseAuthentication();
app.UseAuthorization();
app.MapOperations();
app.Run();
