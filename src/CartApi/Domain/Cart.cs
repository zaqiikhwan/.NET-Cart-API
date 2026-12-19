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
    private readonly Lock _sync = new();
    private readonly Dictionary<string, CartItem> _items = new();

    private DateTimeOffset _updatedAt;
    private CartStatus _status = CartStatus.Active;
    private DateTimeOffset? _checkoutCancelledAt;
    private bool _reminderConsent;
    private int _remindersSent;
    private DateTimeOffset? _lastReminderAt;
    private long _version = 1;
    private long _persistedVersion;

    public Cart(string userId, DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User id is required.", nameof(userId));

        UserId = userId;
        CreatedAt = createdAt;
        _updatedAt = createdAt;
    }

    public static Cart Rehydrate(
        string userId,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        CartStatus status,
        DateTimeOffset? checkoutCancelledAt,
        bool reminderConsent,
        int remindersSent,
        DateTimeOffset? lastReminderAt,
        IEnumerable<CartItem> items,
        long version = 1)
    {
        var cart = new Cart(userId, createdAt)
        {
            _updatedAt = updatedAt,
            _status = status,
            _checkoutCancelledAt = checkoutCancelledAt,
            _reminderConsent = reminderConsent,
            _remindersSent = remindersSent,
            _lastReminderAt = lastReminderAt,
            _version = version,
            _persistedVersion = version
        };

        foreach (var item in items)
            cart._items[item.ProductId] = item;

        return cart;
    }

    public string UserId { get; }
    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get { lock (_sync) return _updatedAt; } }
    public CartStatus Status { get { lock (_sync) return _status; } }

    /// <summary>When checkout was last cancelled; null if never cancelled (CART-142).</summary>
    public DateTimeOffset? CheckoutCancelledAt { get { lock (_sync) return _checkoutCancelledAt; } }

    /// <summary>Explicit marketing reminder consent; off by default (CART-142).</summary>
    public bool ReminderConsent { get { lock (_sync) return _reminderConsent; } }

    /// <summary>Number of reminders sent in the current cancel cycle (CART-142).</summary>
    public int RemindersSent { get { lock (_sync) return _remindersSent; } }

    /// <summary>When the last reminder in the current cycle was recorded (CART-142).</summary>
    public DateTimeOffset? LastReminderAt { get { lock (_sync) return _lastReminderAt; } }

    /// <summary>Monotonic optimistic-concurrency version (used for ETag / RowVersion).</summary>
    public long Version { get { lock (_sync) return _version; } }

    /// <summary>Version last persisted to storage (0 for brand-new carts).</summary>
    public long PersistedVersion { get { lock (_sync) return _persistedVersion; } }

    public void MarkPersisted()
    {
        lock (_sync) _persistedVersion = _version;
    }

    public IReadOnlyCollection<CartItem> Items
    {
        get
        {
            lock (_sync) return _items.Values.ToList();
        }
    }

    public decimal Total
    {
        get
        {
            lock (_sync) return _items.Values.Sum(i => i.LineTotal);
        }
    }

    public bool IsEmpty
    {
        get
        {
            lock (_sync) return _items.Count == 0;
        }
    }

    public void AddItem(string productId, int quantity, decimal unitPrice, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(productId))
            throw new ArgumentException("Product id is required.", nameof(productId));
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        if (unitPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Price cannot be negative.");

        lock (_sync)
        {
            EnsureActive();

            _items[productId] = _items.TryGetValue(productId, out var existing)
                ? existing with { Quantity = checked(existing.Quantity + quantity), UnitPrice = unitPrice }
                : new CartItem(productId, quantity, unitPrice);

            ResetReminderCycle();
            _updatedAt = now;
            _version++;
        }
    }

    public bool RemoveItem(string productId, DateTimeOffset now)
    {
        lock (_sync)
        {
            EnsureActive();
            var removed = _items.Remove(productId);
            if (removed)
            {
                ResetReminderCycle();
                _updatedAt = now;
                _version++;
            }
            return removed;
        }
    }

    public void StartCheckout(DateTimeOffset now)
    {
        lock (_sync)
        {
            EnsureActive();
            if (_items.Count == 0)
                throw new InvalidOperationException("Cannot check out an empty cart.");

            _status = CartStatus.CheckingOut;
            ResetReminderCycle();
            _updatedAt = now;
            _version++;
        }
    }

    /// <summary>
    /// Cancels checkout but keeps the cart: it becomes editable again with the same
    /// items and prices, and starts a fresh reminder cycle at the cancel time.
    /// </summary>
    public void CancelCheckout(DateTimeOffset now)
    {
        lock (_sync)
        {
            if (_status != CartStatus.CheckingOut)
                throw new InvalidOperationException("Cart is not in checkout.");

            _status = CartStatus.Active;
            _checkoutCancelledAt = now;
            _remindersSent = 0;
            _lastReminderAt = null;
            _updatedAt = now;
            _version++;
        }
    }

    /// <summary>
    /// Sets explicit reminder consent. Allowed in any status and does not reset the reminder cycle.
    /// </summary>
    public void SetReminderConsent(bool value, DateTimeOffset now)
    {
        lock (_sync)
        {
            _reminderConsent = value;
            _updatedAt = now;
            _version++;
        }
    }

    /// <summary>
    /// Records that a reminder was sent. Throws if the cart is not due at <paramref name="now"/>.
    /// </summary>
    public void RecordReminder(DateTimeOffset now)
    {
        lock (_sync)
        {
            if (!ReminderPolicy.IsDue(this, now))
                throw new InvalidOperationException("Cart is not due for a reminder.");

            _remindersSent++;
            _lastReminderAt = now;
            _version++;
        }
    }

    private void ResetReminderCycle()
    {
        _checkoutCancelledAt = null;
        _remindersSent = 0;
        _lastReminderAt = null;
    }

    private void EnsureActive()
    {
        if (_status != CartStatus.Active)
            throw new InvalidOperationException("Cart is locked while checkout is in progress.");
    }
}
