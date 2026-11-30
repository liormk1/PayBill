using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace PayBill.ServiceDefaults;

public static class ServiceSetup
{
    public static void AddPayBillDefaults(this WebApplicationBuilder builder, string serviceName, bool requiresPostgres = false)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
        builder.Logging.Configure(options => options.ActivityTrackingOptions =
            ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId | ActivityTrackingOptions.ParentId);
        builder.Services.AddProblemDetails();
        builder.Services.AddOpenApi();

        var health = builder.Services.AddHealthChecks()
            .AddCheck("process", () => HealthCheckResult.Healthy(serviceName));

        if (requiresPostgres)
        {
            var connection = builder.Configuration.GetSection("ConnectionStrings")["PayBill"]
                ?? throw new InvalidOperationException("ConnectionStrings:PayBill must be configured.");

            builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connection));
            health.AddCheck<PostgresReadiness>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(3));
        }
    }

    public static void MapPayBillDefaults(this WebApplication app, string serviceName)
    {
        app.UseExceptionHandler();
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = check => !check.Tags.Contains("ready") });
        app.MapHealthChecks("/health/ready");

        if (app.Environment.IsDevelopment())
        {
            app.MapGet("/_dev/service", () => new { service = serviceName });
            app.MapOpenApi();
            app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", serviceName));
        }
    }
}

internal sealed class PostgresReadiness(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
