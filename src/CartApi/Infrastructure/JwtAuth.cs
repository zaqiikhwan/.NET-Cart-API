using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CartApi.Infrastructure;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "CartApi";
    public string Audience { get; set; } = "CartApi.Clients";
    public string SigningKey { get; set; } = "dev-only-super-secret-signing-key-min-32-bytes!";
    public bool EnableDevTokenEndpoint { get; set; } = true;

    public SymmetricSecurityKey GetSymmetricSecurityKey() =>
        new(Encoding.UTF8.GetBytes(SigningKey));
}

public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    public string IssueShopperToken(string userId, TimeSpan? lifetime = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User id is required.", nameof(userId));

        var cfg = options.Value;
        var now = clock.GetUtcNow();
        var expires = now.Add(lifetime ?? TimeSpan.FromHours(1));

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Role, "Shopper")
        };

        var credentials = new SigningCredentials(cfg.GetSymmetricSecurityKey(), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: cfg.Issuer,
            audience: cfg.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class ShopperCartOwnerRequirement : IAuthorizationRequirement;

public sealed class ShopperCartOwnerHandler(IHttpContextAccessor httpContextAccessor)
    : AuthorizationHandler<ShopperCartOwnerRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ShopperCartOwnerRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true || !context.User.IsInRole("Shopper"))
            return Task.CompletedTask;

        var routeUserId = httpContextAccessor.HttpContext?.Request.RouteValues["userId"]?.ToString();
        var tokenUserId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!string.IsNullOrEmpty(routeUserId) &&
            string.Equals(routeUserId, tokenUserId, StringComparison.Ordinal))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
