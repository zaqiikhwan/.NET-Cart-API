using CartApi.Domain;
using Xunit;

namespace CartApi.Tests;

public class ReminderPolicyTests
{
    private static readonly DateTimeOffset CancelTime = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private static Cart CreateCancelledCart(bool consent = true, bool empty = false)
    {
        var cart = new Cart("zaqi", CancelTime.AddMinutes(-10));
        cart.AddItem("SKU-001", 1, 100m, CancelTime.AddMinutes(-5));
        if (consent) cart.SetReminderConsent(true, CancelTime.AddMinutes(-4));
        cart.StartCheckout(CancelTime.AddMinutes(-2));
        cart.CancelCheckout(CancelTime);
        if (empty) cart.RemoveItem("SKU-001", CancelTime.AddMinutes(1));
        return cart;
    }

    [Fact]
    public void Not_due_one_second_before_24h_and_due_at_exact_24h()
    {
        var cart = CreateCancelledCart();

        Assert.False(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1)));
        Assert.True(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromHours(24)));
    }

    [Fact]
    public void After_first_reminder_not_due_before_72h_and_due_at_exact_72h()
    {
        var cart = CreateCancelledCart();
        cart.RecordReminder(CancelTime + TimeSpan.FromHours(24));

        Assert.False(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromHours(72) - TimeSpan.FromSeconds(1)));
        Assert.True(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromHours(72)));
    }

    [Fact]
    public void After_two_reminders_never_due_again()
    {
        var cart = CreateCancelledCart();
        cart.RecordReminder(CancelTime + TimeSpan.FromHours(24));
        cart.RecordReminder(CancelTime + TimeSpan.FromHours(72));

        Assert.False(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromDays(5)));
        Assert.False(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromDays(29)));
    }

    [Fact]
    public void Not_due_at_exact_30_days()
    {
        var cart = CreateCancelledCart();

        Assert.True(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromDays(30) - TimeSpan.FromSeconds(1)));
        Assert.False(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromDays(30)));
    }

    [Fact]
    public void Not_due_without_consent()
    {
        var cart = CreateCancelledCart(consent: false);

        Assert.False(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromHours(24)));
    }

    [Fact]
    public void Not_due_when_empty()
    {
        var cart = CreateCancelledCart(empty: true);

        Assert.False(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromHours(24)));
    }

    [Fact]
    public void Not_due_when_never_cancelled()
    {
        var cart = new Cart("zaqi", CancelTime);
        cart.AddItem("SKU-001", 1, 100m, CancelTime);
        cart.SetReminderConsent(true, CancelTime);

        Assert.False(ReminderPolicy.IsDue(cart, CancelTime + TimeSpan.FromHours(48)));
    }
}
