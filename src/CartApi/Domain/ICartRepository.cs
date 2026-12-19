namespace CartApi.Domain;

public interface ICartRepository
{
    Cart? Get(string userId);
    Cart GetOrAdd(string userId, Func<string, Cart> factory);
    IReadOnlyCollection<Cart> GetAll();
    void Save(Cart cart);
}

public sealed class InMemoryCartRepository : ICartRepository
{
    private readonly Dictionary<string, Cart> _carts = new();
    private readonly Lock _lock = new();

    public Cart? Get(string userId)
    {
        lock (_lock) return _carts.GetValueOrDefault(userId);
    }

    public Cart GetOrAdd(string userId, Func<string, Cart> factory)
    {
        lock (_lock)
        {
            if (_carts.TryGetValue(userId, out var existing))
                return existing;

            var created = factory(userId);
            _carts[userId] = created;
            return created;
        }
    }

    public IReadOnlyCollection<Cart> GetAll()
    {
        lock (_lock) return _carts.Values.ToList();
    }

    public void Save(Cart cart)
    {
        lock (_lock) _carts[cart.UserId] = cart;
    }
}
