namespace CartApi.Domain;

public enum CartStatus
{
    Active,
    CheckingOut
}

public sealed record CartItem(string ProductId, int Quantity, decimal UnitPrice)
{
    public decimal LineTotal => Quantity * UnitPrice;
}

public sealed class Cart
{
    private readonly Dictionary<string, CartItem> _items = new();

    public Cart(string userId, DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User id is required.", nameof(userId));

        UserId = userId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public string UserId { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public CartStatus Status { get; private set; } = CartStatus.Active;

    /// <summary>When checkout was last cancelled; null if never cancelled (CART-142).</summary>
    public DateTimeOffset? CheckoutCancelledAt { get; private set; }

    public IReadOnlyCollection<CartItem> Items => _items.Values;
    public decimal Total => _items.Values.Sum(i => i.LineTotal);
    public bool IsEmpty => _items.Count == 0;

    public void AddItem(string productId, int quantity, decimal unitPrice, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(productId))
            throw new ArgumentException("Product id is required.", nameof(productId));
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        if (unitPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Price cannot be negative.");
        EnsureActive();

        _items[productId] = _items.TryGetValue(productId, out var existing)
            ? existing with { Quantity = existing.Quantity + quantity, UnitPrice = unitPrice }
            : new CartItem(productId, quantity, unitPrice);

        UpdatedAt = now;
    }

    public bool RemoveItem(string productId, DateTimeOffset now)
    {
        EnsureActive();
        var removed = _items.Remove(productId);
        if (removed) UpdatedAt = now;
        return removed;
    }

    public void StartCheckout(DateTimeOffset now)
    {
        EnsureActive();
        if (IsEmpty)
            throw new InvalidOperationException("Cannot check out an empty cart.");

        Status = CartStatus.CheckingOut;
        UpdatedAt = now;
    }

    /// <summary>
    /// Cancels checkout but keeps the cart: it becomes editable again with the same
    /// items and prices, and the cancel time is recorded.
    /// </summary>
    public void CancelCheckout(DateTimeOffset now)
    {
        if (Status != CartStatus.CheckingOut)
            throw new InvalidOperationException("Cart is not in checkout.");

        Status = CartStatus.Active;
        CheckoutCancelledAt = now;
        UpdatedAt = now;
    }

    private void EnsureActive()
    {
        if (Status != CartStatus.Active)
            throw new InvalidOperationException("Cart is locked while checkout is in progress.");
    }
}
