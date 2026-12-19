namespace CartApi.Domain;

public static class ReminderPolicy
{
    public static readonly TimeSpan FirstReminderAfter = TimeSpan.FromHours(24);
    public static readonly TimeSpan SecondReminderAfter = TimeSpan.FromHours(72);
    public static readonly TimeSpan ReminderWindow = TimeSpan.FromDays(30);
    public const int MaxReminders = 2;

    public static bool IsDue(Cart cart, DateTimeOffset now)
    {
        if (!cart.ReminderConsent) return false;
        if (cart.IsEmpty) return false;
        if (cart.CheckoutCancelledAt is not { } cancelledAt) return false;
        if (now >= cancelledAt + ReminderWindow) return false;

        var sent = cart.RemindersSent;
        if (sent >= MaxReminders) return false;

        var nextThreshold = sent == 0 ? FirstReminderAfter : SecondReminderAfter;
        return now >= cancelledAt + nextThreshold;
    }
}
