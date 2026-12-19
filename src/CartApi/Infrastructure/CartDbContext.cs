using CartApi.Domain;
using Microsoft.EntityFrameworkCore;

namespace CartApi.Infrastructure;

public sealed class CartDbContext(DbContextOptions<CartDbContext> options) : DbContext(options)
{
    public DbSet<CartRecord> Carts => Set<CartRecord>();
    public DbSet<CartItemRecord> CartItems => Set<CartItemRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CartRecord>(entity =>
        {
            entity.ToTable("Carts");
            entity.HasKey(c => c.UserId);
            entity.Property(c => c.Status).HasConversion<string>();
            entity.Property(c => c.Version).IsConcurrencyToken();
            entity.HasMany(c => c.Items)
                .WithOne()
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CartItemRecord>(entity =>
        {
            entity.ToTable("CartItems");
            entity.HasKey(i => new { i.UserId, i.ProductId });
        });
    }
}

public sealed class CartRecord
{
    public string UserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public CartStatus Status { get; set; }
    public DateTimeOffset? CheckoutCancelledAt { get; set; }
    public bool ReminderConsent { get; set; }
    public int RemindersSent { get; set; }
    public DateTimeOffset? LastReminderAt { get; set; }
    public long Version { get; set; } = 1;
    public List<CartItemRecord> Items { get; set; } = [];
}

public sealed class CartItemRecord
{
    public string UserId { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
