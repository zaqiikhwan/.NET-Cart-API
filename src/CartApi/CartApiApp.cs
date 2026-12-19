using System.Globalization;
using System.Threading.RateLimiting;
using CartApi.Domain;
using CartApi.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace CartApi;

public static class CartApiApp
{
    public const string RateLimitPolicy = "cart-api";

    public static WebApplication Build(string[] args, TimeProvider? clock = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        var effectiveClock = clock ?? TimeProvider.System;

        builder.Services.AddProblemDetails();
        builder.Services.AddOpenApi();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton(effectiveClock);

        var storageProvider = builder.Configuration["Storage:Provider"] ?? "Sqlite";
        var healthChecks = builder.Services.AddHealthChecks();

        if (string.Equals(storageProvider, "InMemory", StringComparison.OrdinalIgnoreCase))
        {
            builder.Services.AddSingleton<ICartRepository, InMemoryCartRepository>();
        }
        else
        {
            var connectionString = builder.Configuration.GetConnectionString("CartDb") ?? "Data Source=cart.db";
            builder.Services.AddDbContextFactory<CartDbContext>(options => options.UseSqlite(connectionString));
            builder.Services.AddSingleton<ICartRepository, SqliteCartRepository>();
            healthChecks.AddCheck<CartDbHealthCheck>("sqlite");
        }

        builder.Services.AddSingleton<CartService>();

        var jwtOptions = new JwtOptions();
        builder.Configuration.GetSection("Auth:Jwt").Bind(jwtOptions);
        builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Auth:Jwt"));
        builder.Services.AddSingleton<JwtTokenService>();
        builder.Services.AddSingleton<IAuthorizationHandler, ShopperCartOwnerHandler>();

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TimeProvider = effectiveClock;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwtOptions.GetSymmetricSecurityKey(),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(5),
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = effectiveClock.GetUtcNow().UtcDateTime;
                        return (notBefore is null || now >= notBefore.Value.AddSeconds(-5))
                            && (expires is null || now <= expires.Value.AddSeconds(5));
                    }
                };
            })
            .AddScheme<ApiKeyOptions, ApiKeyAuthenticationHandler>(ApiKeyOptions.SchemeName, options =>
            {
                builder.Configuration.GetSection("Auth").Bind(options);
            });

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("Shopper", policy =>
            {
                policy.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme);
                policy.Requirements.Add(new ShopperCartOwnerRequirement());
            })
            .AddPolicy("Marketing", policy =>
            {
                policy.AddAuthenticationSchemes(ApiKeyOptions.SchemeName);
                policy.RequireRole("Marketing");
            });

        var permitLimit = builder.Configuration.GetValue("RateLimiting:PermitLimit", 100);
        var windowSeconds = builder.Configuration.GetValue("RateLimiting:WindowSeconds", 60);

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "application/problem+json";
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = "Rate limit exceeded. Please try again later."
                };
                await context.HttpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            };
            options.AddFixedWindowLimiter(RateLimitPolicy, limiter =>
            {
                limiter.PermitLimit = permitLimit;
                limiter.Window = TimeSpan.FromSeconds(windowSeconds);
                limiter.QueueLimit = 0;
            });
        });

        var app = builder.Build();

        if (!string.Equals(storageProvider, "InMemory", StringComparison.OrdinalIgnoreCase))
        {
            var dbFactory = app.Services.GetRequiredService<IDbContextFactory<CartDbContext>>();
            using var db = dbFactory.CreateDbContext();
            db.Database.Migrate();
        }

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapCartEndpoints(jwtOptions.EnableDevTokenEndpoint);
        return app;
    }

    public static void MapCartEndpoints(this IEndpointRouteBuilder app, bool enableDevTokenEndpoint = false)
    {
        app.MapGet("/", () => "Cart API demo for Suit Connect. See CartApi.http or /docs.")
            .AllowAnonymous();

        app.MapHealthChecks("/health")
            .AllowAnonymous();

        app.MapOpenApi()
            .AllowAnonymous();

        app.MapGet("/docs", () => Results.Content(ScalarDocsHtml, "text/html"))
            .ExcludeFromDescription()
            .AllowAnonymous();

        if (enableDevTokenEndpoint)
        {
            app.MapPost("/auth/token", (TokenRequest request, JwtTokenService tokens) =>
            {
                if (string.IsNullOrWhiteSpace(request.UserId))
                {
                    return Results.Problem(
                        detail: "UserId is required.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                var jwt = tokens.IssueShopperToken(request.UserId);
                return Results.Ok(new TokenResponse(jwt, "Bearer", 3600));
            })
            .AllowAnonymous()
            .WithTags("Auth (Dev)");
        }

        // Marketing endpoints (API key auth)
        app.MapGet("/carts/reminders/due", (CartService service) =>
                Results.Ok(service.ListDueReminders().Select(ToDueReminderDto).ToList()))
            .RequireAuthorization("Marketing")
            .RequireRateLimiting(RateLimitPolicy)
            .WithTags("Marketing Reminders");

        app.MapPost("/carts/{userId}/reminders", (string userId, CartService service) =>
        {
            try
            {
                return service.RecordReminder(userId) switch
                {
                    RecordReminderResult.Recorded => Results.NoContent(),
                    RecordReminderResult.NotFound => Results.NotFound(),
                    RecordReminderResult.NotDue => Results.Problem(
                        detail: "Cart is not due for a reminder.",
                        statusCode: StatusCodes.Status409Conflict),
                    _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
                };
            }
            catch (CartConcurrencyException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        })
        .RequireAuthorization("Marketing")
        .RequireRateLimiting(RateLimitPolicy)
        .WithTags("Marketing Reminders");

        // Shopper endpoints (JWT Bearer auth + per-user isolation + ETag/If-Match)
        var carts = app.MapGroup("/carts/{userId}")
            .RequireAuthorization("Shopper")
            .RequireRateLimiting(RateLimitPolicy)
            .WithTags("Shopper Cart");

        carts.MapGet("/", (string userId, HttpResponse response, CartService service) =>
        {
            if (service.Find(userId) is not { } cart)
                return Results.NotFound();

            SetETag(response, cart);
            return Results.Ok(ToDto(cart));
        });

        carts.MapPost("/items", (string userId, AddItemRequest request, HttpRequest httpRequest, HttpResponse response, CartService service) =>
        {
            if (CheckPrecondition(httpRequest, service, userId) is { } failed)
                return failed;

            try
            {
                var cart = service.AddItem(userId, request.ProductId, request.Quantity, request.UnitPrice);
                SetETag(response, cart);
                return Results.Ok(ToDto(cart));
            }
            catch (CartConcurrencyException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        carts.MapDelete("/items/{productId}", (string userId, string productId, HttpRequest httpRequest, CartService service) =>
        {
            if (CheckPrecondition(httpRequest, service, userId) is { } failed)
                return failed;

            try
            {
                return service.RemoveItem(userId, productId) ? Results.NoContent() : Results.NotFound();
            }
            catch (CartConcurrencyException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        carts.MapPost("/checkout", (string userId, HttpRequest httpRequest, HttpResponse response, CartService service) =>
        {
            if (CheckPrecondition(httpRequest, service, userId) is { } failed)
                return failed;

            try
            {
                var cart = service.StartCheckout(userId);
                SetETag(response, cart);
                return Results.Ok(ToDto(cart));
            }
            catch (KeyNotFoundException)
            {
                return Results.NotFound();
            }
            catch (CartConcurrencyException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        carts.MapPost("/checkout/cancel", (string userId, HttpRequest httpRequest, CartService service) =>
        {
            if (CheckPrecondition(httpRequest, service, userId) is { } failed)
                return failed;

            try
            {
                return service.CancelCheckout(userId) switch
                {
                    CancelCheckoutResult.Cancelled => Results.NoContent(),
                    CancelCheckoutResult.NotFound => Results.NotFound(),
                    CancelCheckoutResult.NotInCheckout => Results.Problem(
                        detail: "Cart is not in checkout.",
                        statusCode: StatusCodes.Status409Conflict),
                    _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
                };
            }
            catch (CartConcurrencyException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });

        carts.MapPut("/reminder-consent", (string userId, SetConsentRequest request, HttpRequest httpRequest, HttpResponse response, CartService service) =>
        {
            if (CheckPrecondition(httpRequest, service, userId) is { } failed)
                return failed;

            try
            {
                if (service.SetReminderConsent(userId, request.Consent) is not { } cart)
                    return Results.NotFound();

                SetETag(response, cart);
                return Results.Ok(ToDto(cart));
            }
            catch (CartConcurrencyException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
    }

    private static void SetETag(HttpResponse response, Cart cart) =>
        response.Headers.ETag = FormatETag(cart.Version);

    private static string FormatETag(long version) =>
        $"\"{version.ToString(CultureInfo.InvariantCulture)}\"";

    private static IResult? CheckPrecondition(HttpRequest request, CartService service, string userId)
    {
        if (!request.Headers.TryGetValue("If-Match", out var ifMatchValues))
            return null;

        var ifMatch = ifMatchValues.ToString().Trim();
        if (string.IsNullOrEmpty(ifMatch) || ifMatch == "*")
            return null;

        var existing = service.Find(userId);
        if (existing is null)
            return null;

        var currentETag = FormatETag(existing.Version);
        if (!string.Equals(ifMatch, currentETag, StringComparison.Ordinal))
        {
            return Results.Problem(
                title: "Precondition Failed",
                detail: $"ETag mismatch: expected {currentETag}, got {ifMatch}.",
                statusCode: StatusCodes.Status412PreconditionFailed);
        }

        return null;
    }

    private const string ScalarDocsHtml = """
        <!doctype html>
        <html>
          <head>
            <title>Cart API Docs</title>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1" />
          </head>
          <body>
            <script id="api-reference" data-url="/openapi/v1.json"></script>
            <script src="https://cdn.jsdelivr.net/npm/@scalar/api-reference"></script>
          </body>
        </html>
        """;

    private static CartDto ToDto(Cart cart) => new(
        cart.UserId,
        cart.Status.ToString(),
        cart.Items.Select(i => new CartItemDto(i.ProductId, i.Quantity, i.UnitPrice, i.LineTotal)).ToList(),
        cart.Total,
        cart.UpdatedAt,
        cart.CheckoutCancelledAt,
        cart.ReminderConsent,
        cart.RemindersSent,
        cart.Version);

    private static DueReminderDto ToDueReminderDto(Cart cart) => new(
        cart.UserId,
        cart.Items.Select(i => new CartItemDto(i.ProductId, i.Quantity, i.UnitPrice, i.LineTotal)).ToList(),
        cart.Total,
        cart.CheckoutCancelledAt!.Value,
        cart.RemindersSent);
}

public sealed record TokenRequest(string UserId);
public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresInSeconds);
public sealed record AddItemRequest(string ProductId, int Quantity, decimal UnitPrice);
public sealed record SetConsentRequest(bool Consent);
public sealed record CartItemDto(string ProductId, int Quantity, decimal UnitPrice, decimal LineTotal);
public sealed record CartDto(
    string UserId,
    string Status,
    IReadOnlyList<CartItemDto> Items,
    decimal Total,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CheckoutCancelledAt,
    bool ReminderConsent,
    int RemindersSent,
    long Version);
public sealed record DueReminderDto(
    string UserId,
    IReadOnlyList<CartItemDto> Items,
    decimal Total,
    DateTimeOffset CheckoutCancelledAt,
    int RemindersSent);
