using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CartApi.Infrastructure;

public sealed class ApiKeyOptions : AuthenticationSchemeOptions
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-Api-Key";

    public string ShopperApiKey { get; set; } = "dev-shopper-key";
    public string MarketingApiKey { get; set; } = "dev-marketing-key";
}

public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<ApiKeyOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<ApiKeyOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyOptions.HeaderName, out var providedValues))
            return Task.FromResult(AuthenticateResult.NoResult());

        var provided = providedValues.ToString();
        if (string.IsNullOrEmpty(provided))
            return Task.FromResult(AuthenticateResult.Fail("API key header is empty."));

        var role = MatchRole(provided);
        if (role is null)
            return Task.FromResult(AuthenticateResult.Fail("Invalid API key."));

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, role),
            new Claim(ClaimTypes.Role, role)
        };
        var identity = new ClaimsIdentity(claims, ApiKeyOptions.SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, ApiKeyOptions.SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    private string? MatchRole(string provided)
    {
        if (FixedTimeEquals(provided, Options.ShopperApiKey))
            return "Shopper";
        if (FixedTimeEquals(provided, Options.MarketingApiKey))
            return "Marketing";
        return null;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length
            && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }
}
