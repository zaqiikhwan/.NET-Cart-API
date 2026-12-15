using CartApi.Domain;
using Xunit;

namespace CartApi.Tests;

public class CartServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly FixedClock _clock = new(Start);
    private readonly InMemoryCartRepository _repository = new();
    private readonly CartService _service;

    public CartServiceTests()
    {
        _service = new CartService(_repository, _clock);
    }

    [Fact]
    public void AddItem_creates_cart_and_sums_total()
    {
        _service.AddItem("zaqi", "SKU-001", 2, 150_000m);
        var cart = _service.AddItem("zaqi", "SKU-002", 1, 50_000m);

        Assert.Equal(2, cart.Items.Count);
        Assert.Equal(350_000m, cart.Total);
    }

    [Fact]
    public void AddItem_same_product_increases_quantity()
    {
        _service.AddItem("zaqi", "SKU-001", 1, 150_000m);
        var cart = _service.AddItem("zaqi", "SKU-001", 2, 150_000m);

        var item = Assert.Single(cart.Items);
        Assert.Equal(3, item.Quantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddItem_rejects_non_positive_quantity(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _service.AddItem("zaqi", "SKU-001", quantity, 10m));
    }

    [Fact]
    public void StartCheckout_on_empty_cart_fails()
    {
        _service.GetOrCreate("zaqi");

        Assert.Throws<InvalidOperationException>(() => _service.StartCheckout("zaqi"));
    }

    [Fact]
    public void Cart_is_locked_during_checkout()
    {
        _service.AddItem("zaqi", "SKU-001", 1, 10m);
        _service.StartCheckout("zaqi");

        Assert.Throws<InvalidOperationException>(
            () => _service.AddItem("zaqi", "SKU-002", 1, 10m));
    }

    [Fact]
    public void CancelCheckout_currently_deletes_the_cart()
    {
        // Documents today's behaviour. CART-142 will change this test.
        _service.AddItem("zaqi", "SKU-001", 1, 10m);
        _service.StartCheckout("zaqi");

        var cancelled = _service.CancelCheckout("zaqi");

        Assert.True(cancelled);
        Assert.Null(_service.Find("zaqi"));
    }

    [Fact]
    public void CancelCheckout_without_checkout_does_nothing()
    {
        _service.AddItem("zaqi", "SKU-001", 1, 10m);

        Assert.False(_service.CancelCheckout("zaqi"));
        Assert.NotNull(_service.Find("zaqi"));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
