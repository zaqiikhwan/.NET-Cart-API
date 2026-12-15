using CartApi.Domain;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ICartRepository, InMemoryCartRepository>();
builder.Services.AddSingleton<CartService>();

var app = builder.Build();

app.MapGet("/", () => "Cart API demo for Suit Connect. See CartApi.http.");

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
    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
    {
        return Results.BadRequest(new { error = ex.Message });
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
        return Results.BadRequest(new { error = ex.Message });
    }
});

carts.MapPost("/checkout", (string userId, CartService service) =>
{
    try
    {
        return Results.Ok(ToDto(service.StartCheckout(userId)));
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

carts.MapPost("/checkout/cancel", (string userId, CartService service) =>
    service.CancelCheckout(userId) ? Results.NoContent() : Results.NotFound());

app.Run();

static CartDto ToDto(Cart cart) => new(
    cart.UserId,
    cart.Status.ToString(),
    cart.Items.Select(i => new CartItemDto(i.ProductId, i.Quantity, i.UnitPrice, i.LineTotal)).ToList(),
    cart.Total,
    cart.UpdatedAt,
    cart.CheckoutCancelledAt);

public sealed record AddItemRequest(string ProductId, int Quantity, decimal UnitPrice);
public sealed record CartItemDto(string ProductId, int Quantity, decimal UnitPrice, decimal LineTotal);
public sealed record CartDto(string UserId, string Status, IReadOnlyList<CartItemDto> Items, decimal Total, DateTimeOffset UpdatedAt, DateTimeOffset? CheckoutCancelledAt);

public partial class Program { }
