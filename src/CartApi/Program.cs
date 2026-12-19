using CartApi.Domain;

var app = CartApiApp.Build(args);
app.Run();

public static class CartApiApp
{
    public static WebApplication Build(string[] args, TimeProvider? clock = null)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddProblemDetails();
        builder.Services.AddSingleton(clock ?? TimeProvider.System);
        builder.Services.AddSingleton<ICartRepository, InMemoryCartRepository>();
        builder.Services.AddSingleton<CartService>();

        var app = builder.Build();
        app.MapCartEndpoints();
        return app;
    }

    public static void MapCartEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/", () => "Cart API demo for Suit Connect. See CartApi.http.");

        app.MapGet("/carts/reminders/due", (CartService service) =>
            Results.Ok(service.ListDueReminders().Select(ToDueReminderDto).ToList()));

        var carts = app.MapGroup("/carts/{userId}");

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

        carts.MapPost("/reminders", (string userId, CartService service) =>
            service.RecordReminder(userId) switch
            {
                RecordReminderResult.Recorded => Results.NoContent(),
                RecordReminderResult.NotFound => Results.NotFound(),
                RecordReminderResult.NotDue => Results.Problem(
                    detail: "Cart is not due for a reminder.",
                    statusCode: StatusCodes.Status409Conflict),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            });
    }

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

public partial class Program { }
