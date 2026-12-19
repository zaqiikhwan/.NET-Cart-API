using CartApi.Domain;
using Xunit;

namespace CartApi.Tests;

public class ReminderConsentTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly TestClock _clock = new(Start);
    private readonly InMemoryCartRepository _repository = new();
    private readonly CartService _service;

    public ReminderConsentTests()
    {
        _service = new CartService(_repository, _clock);
    }

    [Fact]
    public void New_cart_has_reminder_consent_off_by_default()
    {
        var cart = _service.AddItem("zaqi", "SKU-001", 1, 10m);

        Assert.False(cart.ReminderConsent);
    }

    [Fact]
    public void SetReminderConsent_true_turns_consent_on()
    {
        _service.AddItem("zaqi", "SKU-001", 1, 10m);
        _clock.Advance(TimeSpan.FromMinutes(1));

        var cart = _service.SetReminderConsent("zaqi", true);

        Assert.NotNull(cart);
        Assert.True(cart.ReminderConsent);
        Assert.Equal(_clock.Now, cart.UpdatedAt);
    }

    [Fact]
    public void SetReminderConsent_false_withdraws_consent()
    {
        _service.AddItem("zaqi", "SKU-001", 1, 10m);
        _service.SetReminderConsent("zaqi", true);

        var cart = _service.SetReminderConsent("zaqi", false);

        Assert.NotNull(cart);
        Assert.False(cart.ReminderConsent);
    }

    [Fact]
    public void SetReminderConsent_works_while_checking_out()
    {
        _service.AddItem("zaqi", "SKU-001", 1, 10m);
        _service.StartCheckout("zaqi");

        var cart = _service.SetReminderConsent("zaqi", true);

        Assert.NotNull(cart);
        Assert.True(cart.ReminderConsent);
        Assert.Equal(CartStatus.CheckingOut, cart.Status);
    }

    [Fact]
    public void Consent_persists_across_add_remove_and_start_checkout()
    {
        _service.AddItem("zaqi", "SKU-001", 1, 10m);
        _service.SetReminderConsent("zaqi", true);

        _service.AddItem("zaqi", "SKU-002", 1, 20m);
        Assert.True(_service.Find("zaqi")!.ReminderConsent);

        _service.RemoveItem("zaqi", "SKU-002");
        Assert.True(_service.Find("zaqi")!.ReminderConsent);

        _service.StartCheckout("zaqi");
        Assert.True(_service.Find("zaqi")!.ReminderConsent);
    }

    [Fact]
    public void SetReminderConsent_for_missing_cart_returns_null()
    {
        var cart = _service.SetReminderConsent("missing", true);

        Assert.Null(cart);
    }
}
