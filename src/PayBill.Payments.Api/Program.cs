using Microsoft.AspNetCore.OpenApi;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PayBill.Application;
using PayBill.Infrastructure;
using PayBill.Payments.Api;
using PayBill.ServiceDefaults;

const string serviceName = "paybill.payments";
var builder = WebApplication.CreateBuilder(args);
builder.AddPayBillDefaults(serviceName, requiresPostgres: true);
builder.AddPaymentAuthentication();
builder.Services.Configure<OpenApiOptions>("v1", options => options.AddDocumentTransformer<PaymentOpenApi>());
builder.Services.AddDbContext<PaymentDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<NpgsqlDataSource>(),
        postgres => postgres.MigrationsAssembly(typeof(Program).Assembly.GetName().Name)));
builder.Services.AddScoped<PostgresPaymentStore>();
builder.Services.AddScoped<IPaymentStore>(services => services.GetRequiredService<PostgresPaymentStore>());
builder.Services.AddScoped<ILegacyBillReader, DemoLegacyBillReader>();
builder.Services.AddScoped<ILegacyBillWriter, DemoLegacyBillWriter>();
builder.Services.AddScoped<IPaymentProvider, DemoPaymentProvider>();
builder.Services.AddScoped<PaymentService>();

var app = builder.Build();
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Test"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<PaymentDbContext>().Database.MigrateAsync();
    if (app.Configuration["Operations:ReaderPassword"] is { Length: > 0 } readerPassword)
        await DemoDatabaseRoles.ConfigureReaderAsync(scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>(), readerPassword);
}
app.UseAuthentication();
app.UseAuthorization();
app.MapPayBillDefaults(serviceName);
app.MapDevelopmentTokens();
app.MapPayments();
app.MapProviderOutcome();
app.MapCheckouts();
app.Run();
