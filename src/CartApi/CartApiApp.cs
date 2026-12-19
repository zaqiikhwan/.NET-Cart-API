using System.Threading.RateLimiting;
using CartApi.Domain;
using CartApi.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CartApi;

public static class CartApiApp
{
    public const string RateLimitPolicy = "cart-api";

    public static WebApplication Build(string[] args, TimeProvider? clock = null)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddProblemDetails();
        builder.Services.AddOpenApi();
        builder.Services.AddSingleton(clock ?? TimeProvider.System);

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

        builder.Services
            .AddAuthentication(ApiKeyOptions.SchemeName)
            .AddScheme<ApiKeyOptions, ApiKeyAuthenticationHandler>(ApiKeyOptions.SchemeName, options =>
            {
                builder.Configuration.GetSection("Auth").Bind(options);
            });

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("Shopper", policy => policy.RequireRole("Shopper"))
            .AddPolicy("Marketing", policy => policy.RequireRole("Marketing"));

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
            db.Database.EnsureCreated();
        }

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapCartEndpoints();
        return app;
    }

    public static void MapCartEndpoints(this IEndpointRouteBuilder app)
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

        // Marketing endpoints
        app.MapGet("/carts/reminders/due", (CartService service) =>
                Results.Ok(service.ListDueReminders().Select(ToDueReminderDto).ToList()))
            .RequireAuthorization("Marketing")
            .RequireRateLimiting(RateLimitPolicy)
            .WithTags("Marketing Reminders");

        app.MapPost("/carts/{userId}/reminders", (string userId, CartService service) =>
                service.RecordReminder(userId) switch
                {
                    RecordReminderResult.Recorded => Results.NoContent(),
                    RecordReminderResult.NotFound => Results.NotFound(),
                    RecordReminderResult.NotDue => Results.Problem(
                        detail: "Cart is not due for a reminder.",
                        statusCode: StatusCodes.Status409Conflict),
                    _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
                })
            .RequireAuthorization("Marketing")
            .RequireRateLimiting(RateLimitPolicy)
            .WithTags("Marketing Reminders");

        // Shopper endpoints
        var carts = app.MapGroup("/carts/{userId}")
            .RequireAuthorization("Shopper")
            .RequireRateLimiting(RateLimitPolicy)
            .WithTags("Shopper Cart");

        carts.MapGet("/", (string userId, CartService service) =>
            service.Find(userId) is { } cart ? Results.Ok(ToDto(cart)) : Results.NotFound());

        carts.MapPost("/items", (string userId, AddItemRequest request, CartService service) =>
        {
            try
            {
                var cart = service.AddItem(userId, request.ProductId, request.Quantity, request.UnitPrice);
                return Results.Ok(ToDto(cart));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        carts.MapDelete("/items/{productId}", (string userId, string productId, CartService service) =>
        {
            try
            {
                return service.RemoveItem(userId, productId) ? Results.NoContent() : Results.NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        carts.MapPost("/checkout", (string userId, CartService service) =>
        {
            try
            {
                return Results.Ok(ToDto(service.StartCheckout(userId)));
            }
            catch (KeyNotFoundException)
            {
                return Results.NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        carts.MapPost("/checkout/cancel", (string userId, CartService service) =>
            service.CancelCheckout(userId) switch
            {
                CancelCheckoutResult.Cancelled => Results.NoContent(),
                CancelCheckoutResult.NotFound => Results.NotFound(),
                CancelCheckoutResult.NotInCheckout => Results.Problem(
                    detail: "Cart is not in checkout.",
                    statusCode: StatusCodes.Status409Conflict),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            });

        carts.MapPut("/reminder-consent", (string userId, SetConsentRequest request, CartService service) =>
            service.SetReminderConsent(userId, request.Consent) is { } cart
                ? Results.Ok(ToDto(cart))
                : Results.NotFound());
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
        cart.RemindersSent);

    private static DueReminderDto ToDueReminderDto(Cart cart) => new(
        cart.UserId,
        cart.Items.Select(i => new CartItemDto(i.ProductId, i.Quantity, i.UnitPrice, i.LineTotal)).ToList(),
        cart.Total,
        cart.CheckoutCancelledAt!.Value,
        cart.RemindersSent);
}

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
    int RemindersSent);
public sealed record DueReminderDto(
    string UserId,
    IReadOnlyList<CartItemDto> Items,
    decimal Total,
    DateTimeOffset CheckoutCancelledAt,
    int RemindersSent);
