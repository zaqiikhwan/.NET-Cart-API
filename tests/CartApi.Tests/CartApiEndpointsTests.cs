using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CartApi.Tests;

public sealed class CartApiEndpointsTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly TestClock _clock = new(Start);
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = CartApiApp.Build(["--urls", "http://127.0.0.1:0"], _clock);
        await _app.StartAsync();

        var address = _app.Services
            .GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.First();

        _client = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Root_returns_ok_message()
    {
        var response = await _client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Cart API", body);
    }

    [Fact]
    public async Task Missing_cart_endpoints_return_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/carts/missing")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/carts/missing/checkout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/carts/missing/checkout/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync("/carts/missing/reminder-consent", new SetConsentRequest(true))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/carts/missing/reminders", null)).StatusCode);
    }

    [Fact]
    public async Task Invalid_add_item_returns_400_problem_details()
    {
        var response = await _client.PostAsJsonAsync(
            "/carts/zaqi/items",
            new AddItemRequest("SKU-001", 0, 100m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains("positive", problem.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cancel_without_checkout_returns_409_problem_details()
    {
        await _client.PostAsJsonAsync("/carts/zaqi/items", new AddItemRequest("SKU-001", 1, 100m));

        var response = await _client.PostAsync("/carts/zaqi/checkout/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(409, problem.Status);
    }

    [Fact]
    public async Task End_to_end_cart_cancel_consent_and_reminder_flow()
    {
        // 1. Add item
        var addResponse = await _client.PostAsJsonAsync(
            "/carts/zaqi/items",
            new AddItemRequest("SKU-001", 2, 150_000m));
        Assert.Equal(HttpStatusCode.OK, addResponse.StatusCode);
        var cart = await addResponse.Content.ReadFromJsonAsync<CartDto>();
        Assert.NotNull(cart);
        Assert.False(cart.ReminderConsent);
        Assert.Equal(0, cart.RemindersSent);

        // 2. Give consent
        var consentResponse = await _client.PutAsJsonAsync(
            "/carts/zaqi/reminder-consent",
            new SetConsentRequest(true));
        Assert.Equal(HttpStatusCode.OK, consentResponse.StatusCode);
        var consented = await consentResponse.Content.ReadFromJsonAsync<CartDto>();
        Assert.True(consented!.ReminderConsent);

        // 3. Start checkout and cancel
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync("/carts/zaqi/checkout", null)).StatusCode);
        _clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync("/carts/zaqi/checkout/cancel", null)).StatusCode);

        var afterCancel = await _client.GetFromJsonAsync<CartDto>("/carts/zaqi");
        Assert.NotNull(afterCancel);
        Assert.Equal("Active", afterCancel.Status);
        Assert.Equal(_clock.Now, afterCancel.CheckoutCancelledAt);

        // 4. Before 24h: not due, recording returns 409
        var dueEarly = await _client.GetFromJsonAsync<List<DueReminderDto>>("/carts/reminders/due");
        Assert.Empty(dueEarly!);
        var earlyRecord = await _client.PostAsync("/carts/zaqi/reminders", null);
        Assert.Equal(HttpStatusCode.Conflict, earlyRecord.StatusCode);

        // 5. At 24h: due, recording returns 204
        _clock.Advance(TimeSpan.FromHours(24));
        var dueAt24h = await _client.GetFromJsonAsync<List<DueReminderDto>>("/carts/reminders/due");
        var dueItem = Assert.Single(dueAt24h!);
        Assert.Equal("zaqi", dueItem.UserId);
        Assert.Equal(300_000m, dueItem.Total);
        Assert.Equal(0, dueItem.RemindersSent);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync("/carts/zaqi/reminders", null)).StatusCode);

        var afterReminder = await _client.GetFromJsonAsync<CartDto>("/carts/zaqi");
        Assert.Equal(1, afterReminder!.RemindersSent);
    }
}
