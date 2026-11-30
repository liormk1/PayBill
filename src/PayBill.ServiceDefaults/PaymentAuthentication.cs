using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace PayBill.ServiceDefaults;

public static class PaymentAuthentication
{
    private const string DemoIssuer = "paybill-demo";
    private const string DemoAudience = "paybill-api";
    public const string DemoSessionCookie = "paybill-demo-session";
    private static readonly TimeSpan DemoSessionLifetime = TimeSpan.FromHours(1);

    public static void AddPaymentAuthentication(this WebApplicationBuilder builder)
    {
        var useDemo = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Test");
        var demoKey = useDemo ? SigningKey(builder.Configuration) : null;
        var authority = useDemo ? null : RequiredSetting(builder.Configuration, "Auth:Authority");
        var audience = useDemo ? null : RequiredSetting(builder.Configuration, "Auth:Audience");
        var appClient = useDemo ? null : RequiredSetting(builder.Configuration, "Auth:AppClientId");
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            if (useDemo)
            {
                options.TokenValidationParameters = new()
                {
                    ValidIssuer = DemoIssuer,
                    ValidAudience = DemoAudience,
                    IssuerSigningKey = demoKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RoleClaimType = "role",
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(10)
                };
                options.Events = new()
                {
                    OnMessageReceived = context =>
                    {
                        if (string.IsNullOrEmpty(context.Request.Headers.Authorization))
                            context.Token = context.Request.Cookies[DemoSessionCookie];
                        return Task.CompletedTask;
                    }
                };
                return;
            }

            options.Authority = authority;
            options.Audience = audience;
            options.Events = new()
            {
                OnTokenValidated = context =>
                {
                    if (context.Principal?.FindFirstValue("token_use") != "access" ||
                        context.Principal?.FindFirstValue("client_id") != appClient)
                        context.Fail("Expected a Cognito access token for the configured app client.");
                    return Task.CompletedTask;
                }
            };
        });
        builder.Services.AddAuthorizationBuilder().AddPolicy("PaymentCustomer", policy =>
            policy.RequireAuthenticatedUser().RequireAssertion(context =>
                context.User.FindFirstValue("sub") is { Length: > 0 and <= 255 }))
            .AddPolicy("PaymentsOperator", policy => policy.RequireAuthenticatedUser().RequireRole("PaymentsOperator"));
    }

    public static void MapDevelopmentTokens(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Test"))
            return;

        app.MapPost("/_dev/tokens/{identity}", (string identity) =>
        {
            if (identity is not ("customer-a" or "customer-b" or "operator"))
                return Results.NotFound();

            return Results.Ok(new { accessToken = IssueDemoToken(identity, app.Configuration) });
        }).ExcludeFromDescription();

        app.MapPost("/_dev/session/{identity}", (string identity, HttpContext context) =>
        {
            if (!context.Request.HasJsonContentType()) return Results.StatusCode(415);
            if (identity is not ("customer-a" or "customer-b")) return Results.NotFound();

            context.Response.Headers.CacheControl = "no-store";
            context.Response.Cookies.Append(DemoSessionCookie, IssueDemoToken(identity, app.Configuration),
                DemoCookieOptions(context));
            return Results.NoContent();
        }).ExcludeFromDescription();

        app.MapPost("/_dev/session/sign-out", (HttpContext context) =>
        {
            if (!context.Request.HasJsonContentType()) return Results.StatusCode(415);

            context.Response.Headers.CacheControl = "no-store";
            context.Response.Cookies.Delete(DemoSessionCookie, DemoCookieOptions(context));
            return Results.NoContent();
        }).ExcludeFromDescription();
    }

    private static string IssueDemoToken(string identity, IConfiguration configuration)
    {
        List<Claim> claims = [new("sub", identity)];
        if (identity == "operator")
            claims.Add(new("role", "PaymentsOperator"));
        var token = new JwtSecurityToken(DemoIssuer, DemoAudience, claims,
            expires: DateTime.UtcNow.Add(DemoSessionLifetime),
            signingCredentials: new(SigningKey(configuration), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static CookieOptions DemoCookieOptions(HttpContext context) => new()
    {
        HttpOnly = true,
        Secure = context.Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        MaxAge = DemoSessionLifetime
    };

    private static SymmetricSecurityKey SigningKey(IConfiguration configuration)
    {
        var value = configuration["Auth:DemoSigningKey"];
        if (value is null || value.Length != 64 || !value.All(Uri.IsHexDigit))
            throw new InvalidOperationException("Set Auth:DemoSigningKey to a randomly generated 32-byte hex value.");
        return new(Convert.FromHexString(value));
    }

    private static string RequiredSetting(IConfiguration configuration, string key) =>
        configuration[key] is { Length: > 0 } value ? value : throw new InvalidOperationException($"Set {key}.");
}
