using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CartApi;
using CartApi.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CartApi.Tests;

public sealed class CartApiEndpointsTests : IAsyncLifetime, IAsyncDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
    private const string ShopperKey = "test-shopper-key";
    private const string MarketingKey = "test-marketing-key";

    private readonly TestClock _clock = new(Start);
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"cart-http-{Guid.NewGuid():N}.db");
    private WebApplication _app = null!;
    private HttpClient _anonymousClient = null!;
    private HttpClient _shopperClient = null!;
    private HttpClient _marketingClient = null!;

    public async Task InitializeAsync()
    {
        _app = CartApiApp.Build(
            [
                "--urls", "http://127.0.0.1:0",
                "--ConnectionStrings:CartDb", $"Data Source={_dbPath}",
                "--Auth:ShopperApiKey", ShopperKey,
                "--Auth:MarketingApiKey", MarketingKey,
                "--RateLimiting:PermitLimit", "1000"
            ],
            _clock);
        await _app.StartAsync();

        var address = _app.Services
            .GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.First();

        var baseUri = new Uri(address);
        _anonymousClient = new HttpClient { BaseAddress = baseUri };

        _shopperClient = new HttpClient { BaseAddress = baseUri };
        _shopperClient.DefaultRequestHeaders.Add(ApiKeyOptions.HeaderName, ShopperKey);

        _marketingClient = new HttpClient { BaseAddress = baseUri };
        _marketingClient.DefaultRequestHeaders.Add(ApiKeyOptions.HeaderName, MarketingKey);
    }

    public async Task DisposeAsync()
    {
        await DisposeCoreAsync();
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await DisposeCoreAsync();
    }

    private async Task DisposeCoreAsync()
    {
        _anonymousClient.Dispose();
        _shopperClient.Dispose();
        _marketingClient.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }

    [Fact]
    public async Task Public_endpoints_work_without_api_key()
    {
        var root = await _anonymousClient.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, root.StatusCode);
        Assert.Contains("Cart API", await root.Content.ReadAsStringAsync());

        var health = await _anonymousClient.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Healthy", await health.Content.ReadAsStringAsync());

        var openApi = await _anonymousClient.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        using var doc = JsonDocument.Parse(await openApi.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.TryGetProperty("openapi", out _));
        Assert.True(doc.RootElement.TryGetProperty("paths", out _));

        var docs = await _anonymousClient.GetAsync("/docs");
        Assert.Equal(HttpStatusCode.OK, docs.StatusCode);
        Assert.Equal("text/html", docs.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Protected_endpoints_enforce_api_key_and_roles()
    {
        // Missing API key -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonymousClient.GetAsync("/carts/zaqi")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonymousClient.GetAsync("/carts/reminders/due")).StatusCode);

        // Wrong role -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await _shopperClient.GetAsync("/carts/reminders/due")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _shopperClient.PostAsync("/carts/zaqi/reminders", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _marketingClient.GetAsync("/carts/zaqi")).StatusCode);
    }

    [Fact]
    public async Task Missing_cart_endpoints_return_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _shopperClient.GetAsync("/carts/missing")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _shopperClient.PostAsync("/carts/missing/checkout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _shopperClient.PostAsync("/carts/missing/checkout/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _shopperClient.PutAsJsonAsync("/carts/missing/reminder-consent", new SetConsentRequest(true))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _marketingClient.PostAsync("/carts/missing/reminders", null)).StatusCode);
    }

    [Fact]
    public async Task Invalid_add_item_and_overflow_return_400_problem_details()
    {
        var zeroQty = await _shopperClient.PostAsJsonAsync(
            "/carts/zaqi/items",
            new AddItemRequest("SKU-001", 0, 100m));
        Assert.Equal(HttpStatusCode.BadRequest, zeroQty.StatusCode);
        var problem = await zeroQty.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains("positive", problem.Detail, StringComparison.OrdinalIgnoreCase);

        await _shopperClient.PostAsJsonAsync("/carts/overflow/items", new AddItemRequest("SKU-001", int.MaxValue, 1m));
        var overflow = await _shopperClient.PostAsJsonAsync("/carts/overflow/items", new AddItemRequest("SKU-001", 1, 1m));
        Assert.Equal(HttpStatusCode.BadRequest, overflow.StatusCode);
        var overflowProblem = await overflow.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(400, overflowProblem!.Status);
    }

    [Fact]
    public async Task Delete_item_and_empty_checkout_edge_cases()
    {
        await _shopperClient.PostAsJsonAsync("/carts/zaqi/items", new AddItemRequest("SKU-001", 1, 100m));

        // Delete missing item -> 404
        Assert.Equal(HttpStatusCode.NotFound, (await _shopperClient.DeleteAsync("/carts/zaqi/items/MISSING")).StatusCode);

        // Delete existing item -> 204
        Assert.Equal(HttpStatusCode.NoContent, (await _shopperClient.DeleteAsync("/carts/zaqi/items/SKU-001")).StatusCode);

        // Start checkout on empty cart -> 400 ProblemDetails
        var emptyCheckout = await _shopperClient.PostAsync("/carts/zaqi/checkout", null);
        Assert.Equal(HttpStatusCode.BadRequest, emptyCheckout.StatusCode);
        var problem = await emptyCheckout.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(400, problem!.Status);

        // Delete while checking out -> 400 ProblemDetails
        await _shopperClient.PostAsJsonAsync("/carts/zaqi/items", new AddItemRequest("SKU-002", 1, 50m));
        Assert.Equal(HttpStatusCode.OK, (await _shopperClient.PostAsync("/carts/zaqi/checkout", null)).StatusCode);
        var lockedDelete = await _shopperClient.DeleteAsync("/carts/zaqi/items/SKU-002");
        Assert.Equal(HttpStatusCode.BadRequest, lockedDelete.StatusCode);

        // Consent update while checking out -> 200 OK
        var consentDuringCheckout = await _shopperClient.PutAsJsonAsync(
            "/carts/zaqi/reminder-consent",
            new SetConsentRequest(true));
        Assert.Equal(HttpStatusCode.OK, consentDuringCheckout.StatusCode);
    }

    [Fact]
    public async Task Cancel_without_checkout_returns_409_problem_details()
    {
        await _shopperClient.PostAsJsonAsync("/carts/zaqi/items", new AddItemRequest("SKU-001", 1, 100m));

        var response = await _shopperClient.PostAsync("/carts/zaqi/checkout/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(409, problem.Status);
    }

    [Fact]
    public async Task End_to_end_cart_cancel_consent_and_reminder_flow()
    {
        // 1. Add item
        var addResponse = await _shopperClient.PostAsJsonAsync(
            "/carts/zaqi/items",
            new AddItemRequest("SKU-001", 2, 150_000m));
        Assert.Equal(HttpStatusCode.OK, addResponse.StatusCode);
        var cart = await addResponse.Content.ReadFromJsonAsync<CartDto>();
        Assert.NotNull(cart);
        Assert.False(cart.ReminderConsent);
        Assert.Equal(0, cart.RemindersSent);

        // 2. Give consent
        var consentResponse = await _shopperClient.PutAsJsonAsync(
            "/carts/zaqi/reminder-consent",
            new SetConsentRequest(true));
        Assert.Equal(HttpStatusCode.OK, consentResponse.StatusCode);
        var consented = await consentResponse.Content.ReadFromJsonAsync<CartDto>();
        Assert.True(consented!.ReminderConsent);

        // 3. Start checkout and cancel
        Assert.Equal(HttpStatusCode.OK, (await _shopperClient.PostAsync("/carts/zaqi/checkout", null)).StatusCode);
        _clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.NoContent, (await _shopperClient.PostAsync("/carts/zaqi/checkout/cancel", null)).StatusCode);

        var afterCancel = await _shopperClient.GetFromJsonAsync<CartDto>("/carts/zaqi");
        Assert.NotNull(afterCancel);
        Assert.Equal("Active", afterCancel.Status);
        Assert.Equal(_clock.Now, afterCancel.CheckoutCancelledAt);

        // 4. Before 24h: not due, recording returns 409
        var dueEarly = await _marketingClient.GetFromJsonAsync<List<DueReminderDto>>("/carts/reminders/due");
        Assert.Empty(dueEarly!);
        var earlyRecord = await _marketingClient.PostAsync("/carts/zaqi/reminders", null);
        Assert.Equal(HttpStatusCode.Conflict, earlyRecord.StatusCode);

        // 5. At 24h: due, recording returns 204
        _clock.Advance(TimeSpan.FromHours(24));
        var dueAt24h = await _marketingClient.GetFromJsonAsync<List<DueReminderDto>>("/carts/reminders/due");
        var dueItem = Assert.Single(dueAt24h!);
        Assert.Equal("zaqi", dueItem.UserId);
        Assert.Equal(300_000m, dueItem.Total);
        Assert.Equal(0, dueItem.RemindersSent);

        Assert.Equal(HttpStatusCode.NoContent, (await _marketingClient.PostAsync("/carts/zaqi/reminders", null)).StatusCode);

        var afterReminder = await _shopperClient.GetFromJsonAsync<CartDto>("/carts/zaqi");
        Assert.Equal(1, afterReminder!.RemindersSent);
    }

    [Fact]
    public async Task Rate_limiter_returns_429_problem_details_when_exceeded()
    {
        await using var limitedApp = CartApiApp.Build(
            [
                "--urls", "http://127.0.0.1:0",
                "--Storage:Provider", "InMemory",
                "--Auth:ShopperApiKey", ShopperKey,
                "--RateLimiting:PermitLimit", "2",
                "--RateLimiting:WindowSeconds", "60"
            ],
            _clock);
        await limitedApp.StartAsync();

        var address = limitedApp.Services
            .GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.First();

        using var client = new HttpClient { BaseAddress = new Uri(address) };
        client.DefaultRequestHeaders.Add(ApiKeyOptions.HeaderName, ShopperKey);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/carts/u1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/carts/u1")).StatusCode);

        var third = await client.GetAsync("/carts/u1");
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        var problem = await third.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(429, problem!.Status);

        await limitedApp.StopAsync();
    }
}
