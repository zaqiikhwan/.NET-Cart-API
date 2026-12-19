using CartApi.Domain;
using CartApi.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CartApi.Tests;

public sealed class SqliteCartRepositoryTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"cart-test-{Guid.NewGuid():N}.db");
    private readonly string _connectionString;

    public SqliteCartRepositoryTests()
    {
        _connectionString = $"Data Source={_dbPath}";
        using var db = CreateFactory().CreateDbContext();
        db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }

    private SimpleDbContextFactory CreateFactory()
    {
        var options = new DbContextOptionsBuilder<CartDbContext>()
            .UseSqlite(_connectionString)
            .Options;
        return new SimpleDbContextFactory(options);
    }

    [Fact]
    public void Cart_state_persists_across_repository_restarts()
    {
        var start = new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
        var clock = new TestClock(start);

        // First "process"
        var repo1 = new SqliteCartRepository(CreateFactory());
        var service1 = new CartService(repo1, clock);
        service1.AddItem("zaqi", "SKU-001", 2, 150_000m);
        service1.AddItem("zaqi", "SKU-002", 1, 50_000m);
        service1.SetReminderConsent("zaqi", true);
        service1.StartCheckout("zaqi");
        clock.Advance(TimeSpan.FromMinutes(5));
        service1.CancelCheckout("zaqi");
        clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(RecordReminderResult.Recorded, service1.RecordReminder("zaqi"));

        // Second "process" (brand-new repository reading the same SQLite file)
        var repo2 = new SqliteCartRepository(CreateFactory());
        var restored = repo2.Get("zaqi");

        Assert.NotNull(restored);
        Assert.Equal(CartStatus.Active, restored.Status);
        Assert.Equal(2, restored.Items.Count);
        Assert.Equal(350_000m, restored.Total);
        Assert.True(restored.ReminderConsent);
        Assert.Equal(1, restored.RemindersSent);
        Assert.Equal(start.AddMinutes(5), restored.CheckoutCancelledAt);
        Assert.Equal(start.AddMinutes(5).AddHours(24), restored.LastReminderAt);
        Assert.Single(repo2.GetAll());
    }

    [Fact]
    public void Removing_item_persists_deletion_in_sqlite()
    {
        var clock = new TestClock(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
        var repo = new SqliteCartRepository(CreateFactory());
        var service = new CartService(repo, clock);

        service.AddItem("zaqi", "SKU-001", 1, 10m);
        service.AddItem("zaqi", "SKU-002", 1, 20m);
        Assert.True(service.RemoveItem("zaqi", "SKU-001"));

        var reloaded = new SqliteCartRepository(CreateFactory()).Get("zaqi");
        Assert.NotNull(reloaded);
        var remaining = Assert.Single(reloaded.Items);
        Assert.Equal("SKU-002", remaining.ProductId);
    }

    private sealed class SimpleDbContextFactory(DbContextOptions<CartDbContext> options)
        : IDbContextFactory<CartDbContext>
    {
        public CartDbContext CreateDbContext() => new(options);
    }
}
