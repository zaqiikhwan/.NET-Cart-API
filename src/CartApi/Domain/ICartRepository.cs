namespace CartApi.Domain;

public interface ICartRepository
{
    Cart? Get(string userId);
    void Save(Cart cart);
    bool Delete(string userId);
}

public sealed class InMemoryCartRepository : ICartRepository
{
    private readonly Dictionary<string, Cart> _carts = new();
    private readonly object _lock = new();

    public Cart? Get(string userId)
    {
        lock (_lock) return _carts.GetValueOrDefault(userId);
    }

    public void Save(Cart cart)
    {
        lock (_lock) _carts[cart.UserId] = cart;
    }

    public bool Delete(string userId)
    {
        lock (_lock) return _carts.Remove(userId);
    }
}
