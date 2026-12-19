using CartApi.Domain;
using Xunit;

namespace CartApi.Tests;

public class ReminderServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly TestClock _clock = new(Start);
    private readonly InMemoryCartRepository _repository = new();
    private readonly CartService _service;

    public ReminderServiceTests()
    {
        _service = new CartService(_repository, _clock);
    }

    private void PrepareCancelledCart(string userId, bool consent = true)
    {
        _service.AddItem(userId, "SKU-001", 1, 100m);
        if (consent) _service.SetReminderConsent(userId, true);
        _service.StartCheckout(userId);
        _service.CancelCheckout(userId);
    }

    [Fact]
    public void ListDueReminders_returns_only_due_carts()
    {
        PrepareCancelledCart("due-user", consent: true);
        PrepareCancelledCart("no-consent", consent: false);
        _service.AddItem("never-cancelled", "SKU-001", 1, 100m);
        _service.SetReminderConsent("never-cancelled", true);

        _clock.Advance(TimeSpan.FromHours(24));

        var due = _service.ListDueReminders();

        var only = Assert.Single(due);
        Assert.Equal("due-user", only.UserId);
    }

    [Fact]
    public void RecordReminder_on_due_cart_increments_count_and_sets_last_reminder_time()
    {
        PrepareCancelledCart("zaqi");
        _clock.Advance(TimeSpan.FromHours(24));

        var result = _service.RecordReminder("zaqi");

        Assert.Equal(RecordReminderResult.Recorded, result);
        var cart = _service.Find("zaqi")!;
        Assert.Equal(1, cart.RemindersSent);
        Assert.Equal(_clock.Now, cart.LastReminderAt);
    }

    [Fact]
    public void RecordReminder_immediate_retry_returns_NotDue_and_changes_nothing()
    {
        PrepareCancelledCart("zaqi");
        _clock.Advance(TimeSpan.FromHours(24));
        var firstTime = _clock.Now;
        Assert.Equal(RecordReminderResult.Recorded, _service.RecordReminder("zaqi"));

        _clock.Advance(TimeSpan.FromMinutes(1));
        var retry = _service.RecordReminder("zaqi");

        Assert.Equal(RecordReminderResult.NotDue, retry);
        var cart = _service.Find("zaqi")!;
        Assert.Equal(1, cart.RemindersSent);
        Assert.Equal(firstTime, cart.LastReminderAt);
    }

    [Fact]
    public void RecordReminder_for_missing_cart_returns_NotFound()
    {
        Assert.Equal(RecordReminderResult.NotFound, _service.RecordReminder("missing"));
    }

    [Fact]
    public void AddItem_resets_reminder_cycle_but_keeps_consent()
    {
        PrepareCancelledCart("zaqi");
        _clock.Advance(TimeSpan.FromHours(24));
        _service.RecordReminder("zaqi");

        _service.AddItem("zaqi", "SKU-002", 1, 50m);

        var cart = _service.Find("zaqi")!;
        Assert.Null(cart.CheckoutCancelledAt);
        Assert.Equal(0, cart.RemindersSent);
        Assert.Null(cart.LastReminderAt);
        Assert.True(cart.ReminderConsent);
    }

    [Fact]
    public void Successful_RemoveItem_resets_reminder_cycle_but_keeps_consent()
    {
        PrepareCancelledCart("zaqi");
        _clock.Advance(TimeSpan.FromHours(24));
        _service.RecordReminder("zaqi");

        Assert.True(_service.RemoveItem("zaqi", "SKU-001"));

        var cart = _service.Find("zaqi")!;
        Assert.Null(cart.CheckoutCancelledAt);
        Assert.Equal(0, cart.RemindersSent);
        Assert.Null(cart.LastReminderAt);
        Assert.True(cart.ReminderConsent);
    }

    [Fact]
    public void NoOp_RemoveItem_does_not_reset_reminder_cycle()
    {
        PrepareCancelledCart("zaqi");
        _clock.Advance(TimeSpan.FromHours(24));
        _service.RecordReminder("zaqi");
        var cancelTime = _service.Find("zaqi")!.CheckoutCancelledAt;

        Assert.False(_service.RemoveItem("zaqi", "NON-EXISTENT"));

        var cart = _service.Find("zaqi")!;
        Assert.Equal(cancelTime, cart.CheckoutCancelledAt);
        Assert.Equal(1, cart.RemindersSent);
        Assert.NotNull(cart.LastReminderAt);
    }

    [Fact]
    public void StartCheckout_resets_reminder_cycle_and_second_cancel_starts_fresh_cycle()
    {
        PrepareCancelledCart("zaqi");
        _clock.Advance(TimeSpan.FromHours(24));
        _service.RecordReminder("zaqi");

        _service.StartCheckout("zaqi");
        var duringCheckout = _service.Find("zaqi")!;
        Assert.Null(duringCheckout.CheckoutCancelledAt);
        Assert.Equal(0, duringCheckout.RemindersSent);
        Assert.Null(duringCheckout.LastReminderAt);
        Assert.True(duringCheckout.ReminderConsent);

        _clock.Advance(TimeSpan.FromMinutes(10));
        _service.CancelCheckout("zaqi");
        var afterSecondCancel = _service.Find("zaqi")!;
        Assert.Equal(_clock.Now, afterSecondCancel.CheckoutCancelledAt);
        Assert.Equal(0, afterSecondCancel.RemindersSent);
        Assert.Null(afterSecondCancel.LastReminderAt);
    }
}
