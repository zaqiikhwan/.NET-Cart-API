namespace CartApi.Domain;

public sealed class CartService(ICartRepository repository, TimeProvider clock)
{
    public Cart GetOrCreate(string userId)
    {
        var cart = repository.Get(userId);
        if (cart is not null) return cart;

        cart = new Cart(userId, clock.GetUtcNow());
        repository.Save(cart);
        return cart;
    }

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
            ?? throw new InvalidOperationException("Cart not found.");

        cart.StartCheckout(clock.GetUtcNow());
        repository.Save(cart);
        return cart;
    }

    /// <summary>
    /// Cancels checkout and keeps the cart (CART-142). Returns false when there is
    /// no cart or the cart is not in checkout.
    /// </summary>
    public bool CancelCheckout(string userId)
    {
        var cart = repository.Get(userId);
        if (cart is null || cart.Status != CartStatus.CheckingOut) return false;

        cart.CancelCheckout(clock.GetUtcNow());
        repository.Save(cart);
        return true;
    }
}
