using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Mcp;

namespace Mizan.Api.Authentication;

public class ApiKeyAuthenticationSchemeOptions : AuthenticationSchemeOptions
{
    public const string DefaultScheme = "ApiKey";
    public string HeaderName { get; set; } = "X-Api-Key";
    public string ApiKey { get; set; } = string.Empty;
    public string AdminApiKey { get; set; } = string.Empty;

    /// <summary>The bot service's own key. Empty: the shared key does the bot's work.</summary>
    public string TelegramApiKey { get; set; } = string.Empty;

    /// <summary>The prices worker's own key. Empty: the shared key does the worker's work.</summary>
    public string PricesApiKey { get; set; } = string.Empty;
}

/// <summary>Which service a call's key belongs to (#211). Policies admit a service by these claims.</summary>
public static class ServiceClaims
{
    public const string Service = "mizan_service";
    public const string Mcp = "mcp";
    public const string Telegram = "telegram";
    public const string Prices = "prices";
}

public class ApiKeyAuthenticationHandler : AuthenticationHandler<ApiKeyAuthenticationSchemeOptions>
{
    private readonly ILogger<ApiKeyAuthenticationHandler> _logger;
    private readonly IUserStatusService _userStatusService;
    private readonly IMizanDbContext _context;

    public const string GrantHeader = "X-Mcp-Grant";

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<ApiKeyAuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IUserStatusService userStatusService,
        IMizanDbContext context)
        : base(options, logger, encoder)
    {
        _logger = logger.CreateLogger<ApiKeyAuthenticationHandler>();
        _userStatusService = userStatusService;
        _context = context;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(Options.HeaderName, out var extractedApiKey))
        {
            return AuthenticateResult.NoResult();
        }

        if (string.IsNullOrWhiteSpace(Options.ApiKey))
        {
            _logger.LogWarning("API Key is not configured in the server.");
            return AuthenticateResult.Fail("Server configuration error");
        }

        var providedBytes = Encoding.UTF8.GetBytes(extractedApiKey.ToString());
        var isRegularKey = Matches(providedBytes, Options.ApiKey);
        var isAdminKey = Matches(providedBytes, Options.AdminApiKey);
        var isTelegramKey = Matches(providedBytes, Options.TelegramApiKey);
        var isPricesKey = Matches(providedBytes, Options.PricesApiKey);
        if (!isRegularKey && !isAdminKey && !isTelegramKey && !isPricesKey)
        {
            _logger.LogWarning("Invalid API Key provided.");
            return AuthenticateResult.Fail("Invalid API Key");
        }

        // Each key reaches its own service's endpoints. The shared key also covers a service that has
        // no key of its own yet, so a deployment without the new keys runs as before (#211).
        var services = new List<string>();
        if (isRegularKey || isAdminKey) services.Add(ServiceClaims.Mcp);
        if (isTelegramKey || (isRegularKey && string.IsNullOrEmpty(Options.TelegramApiKey))) services.Add(ServiceClaims.Telegram);
        if (isPricesKey || (isRegularKey && string.IsNullOrEmpty(Options.PricesApiKey))) services.Add(ServiceClaims.Prices);
        var keyClaims = services.Select(s => new Claim(ServiceClaims.Service, s)).ToList();

        // The prices worker acts for nobody, and only the MCP service names a connection.
        if (isPricesKey && Request.Headers.ContainsKey("X-Impersonate-User"))
        {
            _logger.LogWarning("Refused the prices worker's key acting for a person.");
            return AuthenticateResult.Fail("This key cannot act for a person");
        }
        if ((isTelegramKey || isPricesKey) && Request.Headers.ContainsKey(GrantHeader))
        {
            _logger.LogWarning("Refused a connection header with a key that is not the MCP service's.");
            return AuthenticateResult.Fail("Invalid connection");
        }

        // The hosted assistant's path (docs/MCP.md): the regular key only, and never for a connection, so the
        // gateway can neither carry an administrator's role nor borrow a connected app's grant.
        var viaGateway = Request.Headers.ContainsKey(GatewayAccess.Header);
        if (viaGateway && (!isRegularKey || Request.Headers.ContainsKey(GrantHeader)))
        {
            _logger.LogWarning("Refused a gateway call with the admin key or a connection.");
            return AuthenticateResult.Fail("Invalid gateway call");
        }

        // Check for impersonation header
        if (Request.Headers.TryGetValue("X-Impersonate-User", out var userIdString) &&
            Guid.TryParse(userIdString, out var userId))
        {
            // Verify user exists and is active
            var status = await _userStatusService.GetStatusAsync(userId, Context.RequestAborted);
            if (!status.IsAllowed)
            {
                _logger.LogWarning("Impersonation failed for user {UserId}.", userId);
                return AuthenticateResult.Fail("Impersonated user invalid");
            }

            // An adapter acting for a person never gains admin power with the regular key: an
            // administrator is served as an ordinary user, so the bot, the usage call and every other
            // adapter work for them while admin endpoints stay closed. Only the admin key, which the
            // MCP service alone holds, carries the role through.
            var roles = ServiceRoles(status.RoleSet, isAdminKey);
            var role = roles[0];

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim("sub", userId.ToString()),
                new Claim("type", "service_impersonation"),
                new Claim("role", role),
            };
            // ClaimTypes.Role is the Identity role claim: one for each role the call may act with (#211).
            claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

            claims.AddRange(keyClaims);
            if (viaGateway) claims.Add(new Claim(GatewayAccess.Claim, GatewayAccess.Path));

            // The MCP service names the connection a call came from. What that
            // connection may do is read from the database here, never taken from
            // the header, so the service cannot widen it by asking.
            if (Request.Headers.TryGetValue(GrantHeader, out var grantHeader))
            {
                if (!Guid.TryParse(grantHeader, out var grantId))
                    return AuthenticateResult.Fail("Invalid connection");

                var grant = await _context.OAuthGrants.AsNoTracking()
                    .FirstOrDefaultAsync(g => g.Id == grantId && g.UserId == userId && g.RevokedAt == null, Context.RequestAborted);
                if (grant is null)
                {
                    _logger.LogWarning("Rejected a call for connection {GrantId}: not found, revoked or not this user's.", grantId);
                    return AuthenticateResult.Fail("The connection is no longer valid");
                }

                var isAdminUser = string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase);
                var scopes = isAdminUser ? grant.Scopes : grant.Scopes.Where(s => !McpScopes.IsAdminScope(s)).ToList();
                claims.Add(new Claim(GrantClaims.GrantId, grant.Id.ToString()));
                claims.Add(new Claim(GrantClaims.Client, grant.ClientId.ToString()));
                claims.Add(new Claim(GrantClaims.Scopes, string.Join(' ', scopes)));
                claims.Add(new Claim(GrantClaims.HouseholdMode, grant.HouseholdMode));
                claims.Add(new Claim(GrantClaims.Households, string.Join(',', grant.HouseholdIds)));
            }

            var identity = new ClaimsIdentity(claims, Scheme.Name, ClaimTypes.NameIdentifier, ClaimTypes.Role);
            var principal = new ClaimsPrincipal(identity);

            // The claims hold grant scopes and household ids; the line keeps only who and as what (#214).
            _logger.LogDebug("ApiKey impersonation for user {UserId} as {Role}.", userId, role);

            var ticket = new AuthenticationTicket(principal, Scheme.Name);

            return AuthenticateResult.Success(ticket);
        }

        // If no impersonation, just authenticate as "Service"
        var serviceClaims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, "service"),
            new Claim("type", "service")
        };
        serviceClaims.AddRange(keyClaims);
        // The gateway lists tools before any person is named (docs/MCP.md).
        if (viaGateway) serviceClaims.Add(new Claim(GatewayAccess.Claim, GatewayAccess.Path));
        var serviceIdentity = new ClaimsIdentity(serviceClaims, Scheme.Name);
        var servicePrincipal = new ClaimsPrincipal(serviceIdentity);
        var serviceTicket = new AuthenticationTicket(servicePrincipal, Scheme.Name);

        return AuthenticateResult.Success(serviceTicket);
    }

    private static bool Matches(byte[] provided, string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        var expected = Encoding.UTF8.GetBytes(key);
        return provided.Length == expected.Length && CryptographicOperations.FixedTimeEquals(provided, expected);
    }

    /// <summary>The role a service call acts with: the person's own, except that only the admin key carries <c>admin</c>.</summary>
    public static string ServiceRole(string accountRole, bool isAdminKey) => ServiceRoles([accountRole], isAdminKey)[0];

    /// <summary>The roles a service call acts with, highest first: the person's own, without <c>admin</c> unless the admin key is used.</summary>
    public static List<string> ServiceRoles(IEnumerable<string> accountRoles, bool isAdminKey) =>
        Mizan.Domain.Users.AccountRoles.Normalize(accountRoles.Where(r =>
            isAdminKey || !string.Equals(r, Mizan.Domain.Users.AccountRoles.Admin, StringComparison.OrdinalIgnoreCase)));
}
