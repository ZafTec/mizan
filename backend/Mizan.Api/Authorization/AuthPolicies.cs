using Microsoft.AspNetCore.Authorization;
using Mizan.Api.Authentication;

namespace Mizan.Api.Authorization;

/// <summary>
/// Every authorization policy the API names, built in one place (#211). Controllers use these
/// constants, never the strings.
/// </summary>
public static class AuthPolicies
{
    /// <summary>A person: by session, bearer token, or a service acting for them.</summary>
    public const string UserOrMcp = "UserOrMcp";

    /// <summary>The same three ways in, but anonymous callers pass too.</summary>
    public const string OptionalUserOrMcp = "OptionalUserOrMcp";

    public const string RequireAdmin = "RequireAdmin";
    public const string RequireTrainer = "RequireTrainer";
    public const string RequirePro = "RequirePro";

    /// <summary>The MCP service, with its own key or the admin key.</summary>
    public const string McpService = "McpService";

    /// <summary>The Telegram bot service, with its own key (or the shared key when it has none).</summary>
    public const string TelegramService = "TelegramService";

    /// <summary>The prices worker acting for nobody.</summary>
    public const string PricesWorker = "PricesWorker";

    /// <summary>A service acting for nobody, reading its runtime settings. Each route also names its own service.</summary>
    public const string InternalService = "InternalService";

    private static readonly string[] PersonSchemes =
    [
        SessionCookieAuthenticationSchemeOptions.DefaultScheme,
        OAuthBearerAuthenticationSchemeOptions.DefaultScheme,
        ApiKeyAuthenticationSchemeOptions.DefaultScheme,
    ];

    public static void AddMizanPolicies(this AuthorizationOptions options)
    {
        options.DefaultPolicy = new AuthorizationPolicyBuilder()
            .AddAuthenticationSchemes(SessionCookieAuthenticationSchemeOptions.DefaultScheme, OAuthBearerAuthenticationSchemeOptions.DefaultScheme)
            .RequireAuthenticatedUser()
            .Build();

        options.AddPolicy(McpService, policy => policy
            .AddAuthenticationSchemes(ApiKeyAuthenticationSchemeOptions.DefaultScheme)
            .RequireAuthenticatedUser()
            .RequireClaim(ServiceClaims.Service, ServiceClaims.Mcp));

        options.AddPolicy(TelegramService, policy => policy
            .AddAuthenticationSchemes(ApiKeyAuthenticationSchemeOptions.DefaultScheme)
            .RequireAuthenticatedUser()
            .RequireClaim(ServiceClaims.Service, ServiceClaims.Telegram));

        // The service key acting for nobody. A session cookie, a bearer token, or a service call
        // impersonating a user never qualifies.
        options.AddPolicy(PricesWorker, policy => policy
            .AddAuthenticationSchemes(ApiKeyAuthenticationSchemeOptions.DefaultScheme)
            .RequireAuthenticatedUser()
            .RequireClaim("type", "service")
            .RequireClaim(ServiceClaims.Service, ServiceClaims.Prices));

        options.AddPolicy(InternalService, policy => policy
            .AddAuthenticationSchemes(ApiKeyAuthenticationSchemeOptions.DefaultScheme)
            .RequireAuthenticatedUser()
            .RequireClaim("type", "service")
            .RequireClaim(ServiceClaims.Service, ServiceClaims.Mcp, ServiceClaims.Telegram, ServiceClaims.Prices));

        options.AddPolicy(UserOrMcp, policy => policy
            .AddAuthenticationSchemes(PersonSchemes)
            .RequireAuthenticatedUser());

        options.AddPolicy(OptionalUserOrMcp, policy => policy
            .AddAuthenticationSchemes(PersonSchemes)
            .RequireAssertion(_ => true));

        options.AddPolicy(RequireAdmin, policy => policy
            .AddAuthenticationSchemes(PersonSchemes)
            .RequireAuthenticatedUser()
            .RequireRole("admin"));

        options.AddPolicy(RequireTrainer, policy => policy
            .AddAuthenticationSchemes(PersonSchemes)
            .RequireAuthenticatedUser()
            .RequireRole("trainer"));

        options.AddPolicy(RequirePro, policy => policy
            .AddAuthenticationSchemes(PersonSchemes)
            .RequireAuthenticatedUser()
            .AddRequirements(new ProRequirement()));
    }
}
