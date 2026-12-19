using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CartApi.Domain;

public enum CancelCheckoutResult
{
    Cancelled,
    NotFound,
    NotInCheckout
}

public enum RecordReminderResult
{
    Recorded,
    NotDue,
    NotFound
}

public sealed partial class CartService(
    ICartRepository repository,
    TimeProvider clock,
    ILogger<CartService>? logger = null)
{
    private readonly ILogger<CartService> _logger = logger ?? NullLogger<CartService>.Instance;

    public Cart GetOrCreate(string userId) =>
        repository.GetOrAdd(userId, id => new Cart(id, clock.GetUtcNow()));

    public Cart? Find(string userId) => repository.Get(userId);

    public Cart AddItem(string userId, string productId, int quantity, decimal unitPrice)
    {
        var cart = GetOrCreate(userId);
        cart.AddItem(productId, quantity, unitPrice, clock.GetUtcNow());
        repository.Save(cart);
        return cart;
    }

    public bool RemoveItem(string userId, string productId)
    {
        var cart = repository.Get(userId);
        if (cart is null) return false;

        var removed = cart.RemoveItem(productId, clock.GetUtcNow());
        repository.Save(cart);
        return removed;
    }

    public Cart StartCheckout(string userId)
    {
        var cart = repository.Get(userId)
            ?? throw new KeyNotFoundException("Cart not found.");

        cart.StartCheckout(clock.GetUtcNow());
        repository.Save(cart);
        return cart;
    }

    /// <summary>
    /// Cancels checkout and keeps the cart (CART-142).
    /// </summary>
    public CancelCheckoutResult CancelCheckout(string userId)
    {
        var cart = repository.Get(userId);
        if (cart is null) return CancelCheckoutResult.NotFound;

        try
        {
            cart.CancelCheckout(clock.GetUtcNow());
        }
        catch (InvalidOperationException)
        {
            return CancelCheckoutResult.NotInCheckout;
        }

        repository.Save(cart);
        LogCheckoutCancelled(_logger, userId, cart.Items.Count, cart.Total);
        return CancelCheckoutResult.Cancelled;
    }

    public Cart? SetReminderConsent(string userId, bool consent)
    {
        var cart = repository.Get(userId);
        if (cart is null) return null;

        cart.SetReminderConsent(consent, clock.GetUtcNow());
        repository.Save(cart);
        LogReminderConsentChanged(_logger, userId, consent);
        return cart;
    }

    public IReadOnlyList<Cart> ListDueReminders()
    {
        var now = clock.GetUtcNow();
        return repository.GetAll()
            .Where(cart => ReminderPolicy.IsDue(cart, now))
            .ToList();
    }

    public RecordReminderResult RecordReminder(string userId)
    {
        var cart = repository.Get(userId);
        if (cart is null) return RecordReminderResult.NotFound;

        try
        {
            cart.RecordReminder(clock.GetUtcNow());
        }
        catch (InvalidOperationException)
        {
            return RecordReminderResult.NotDue;
        }

        repository.Save(cart);
        LogReminderRecorded(_logger, cart.RemindersSent, userId);
        return RecordReminderResult.Recorded;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Checkout cancelled for user {UserId}; cart kept with {ItemCount} items (total {Total})")]
    private static partial void LogCheckoutCancelled(ILogger logger, string userId, int itemCount, decimal total);

    [LoggerMessage(Level = LogLevel.Information, Message = "Reminder consent updated for user {UserId} to {ReminderConsent}")]
    private static partial void LogReminderConsentChanged(ILogger logger, string userId, bool reminderConsent);

    [LoggerMessage(Level = LogLevel.Information, Message = "Reminder #{RemindersSent} recorded for user {UserId}")]
    private static partial void LogReminderRecorded(ILogger logger, int remindersSent, string userId);
}
