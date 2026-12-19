using CartApi.Domain;
using Microsoft.EntityFrameworkCore;

namespace CartApi.Infrastructure;

public sealed class SqliteCartRepository(IDbContextFactory<CartDbContext> dbFactory) : ICartRepository
{
    private readonly Lock _writeLock = new();

    public Cart? Get(string userId)
    {
        using var db = dbFactory.CreateDbContext();
        var record = db.Carts
            .AsNoTracking()
            .Include(c => c.Items)
            .FirstOrDefault(c => c.UserId == userId);

        return record is null ? null : ToDomain(record);
    }

    public Cart GetOrAdd(string userId, Func<string, Cart> factory)
    {
        lock (_writeLock)
        {
            using var db = dbFactory.CreateDbContext();
            var existing = db.Carts
                .AsNoTracking()
                .Include(c => c.Items)
                .FirstOrDefault(c => c.UserId == userId);

            if (existing is not null)
                return ToDomain(existing);

            var created = factory(userId);
            db.Carts.Add(ToRecord(created));
            db.SaveChanges();
            created.MarkPersisted();
            return created;
        }
    }

    public IReadOnlyCollection<Cart> GetAll()
    {
        using var db = dbFactory.CreateDbContext();
        return db.Carts
            .AsNoTracking()
            .Include(c => c.Items)
            .ToList()
            .Select(ToDomain)
            .ToList();
    }

    public void Save(Cart cart)
    {
        lock (_writeLock)
        {
            using var db = dbFactory.CreateDbContext();
            var existing = db.Carts
                .Include(c => c.Items)
                .FirstOrDefault(c => c.UserId == cart.UserId);

            if (existing is null)
            {
                db.Carts.Add(ToRecord(cart));
            }
            else
            {
                if (existing.Version != cart.PersistedVersion)
                    throw new CartConcurrencyException(cart.UserId, cart.PersistedVersion, existing.Version);

                existing.UpdatedAt = cart.UpdatedAt;
                existing.Status = cart.Status;
                existing.CheckoutCancelledAt = cart.CheckoutCancelledAt;
                existing.ReminderConsent = cart.ReminderConsent;
                existing.RemindersSent = cart.RemindersSent;
                existing.LastReminderAt = cart.LastReminderAt;
                existing.Version = cart.Version;

                db.CartItems.RemoveRange(existing.Items);
                existing.Items.Clear();
                foreach (var item in cart.Items)
                {
                    existing.Items.Add(new CartItemRecord
                    {
                        UserId = cart.UserId,
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice
                    });
                }
            }

            try
            {
                db.SaveChanges();
            }
            catch (DbUpdateConcurrencyException)
            {
                var currentVersion = db.Carts
                    .AsNoTracking()
                    .Where(c => c.UserId == cart.UserId)
                    .Select(c => c.Version)
                    .FirstOrDefault();
                throw new CartConcurrencyException(cart.UserId, cart.PersistedVersion, currentVersion);
            }

            cart.MarkPersisted();
        }
    }

    private static Cart ToDomain(CartRecord r) =>
        Cart.Rehydrate(
            r.UserId,
            r.CreatedAt,
            r.UpdatedAt,
            r.Status,
            r.CheckoutCancelledAt,
            r.ReminderConsent,
            r.RemindersSent,
            r.LastReminderAt,
            r.Items.Select(i => new CartItem(i.ProductId, i.Quantity, i.UnitPrice)),
            r.Version);

    private static CartRecord ToRecord(Cart cart) => new()
    {
        UserId = cart.UserId,
        CreatedAt = cart.CreatedAt,
        UpdatedAt = cart.UpdatedAt,
        Status = cart.Status,
        CheckoutCancelledAt = cart.CheckoutCancelledAt,
        ReminderConsent = cart.ReminderConsent,
        RemindersSent = cart.RemindersSent,
        LastReminderAt = cart.LastReminderAt,
        Version = cart.Version,
        Items = cart.Items.Select(i => new CartItemRecord
        {
            UserId = cart.UserId,
            ProductId = i.ProductId,
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice
        }).ToList()
    };
}
