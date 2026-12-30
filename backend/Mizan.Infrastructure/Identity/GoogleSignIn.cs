using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Mizan.Application.Interfaces;

namespace Mizan.Infrastructure.Identity;

/// <summary>
/// Checks Google's ID tokens against its published keys, which are fetched once and again when Google
/// signs with a new one (https://developers.google.com/identity/gsi/web/guides/verify-google-id-token).
/// </summary>
public sealed class GoogleSignIn : IGoogleSignIn
{
    public const string HttpClientName = "google-sign-in";
    public const string DiscoveryAddress = "https://accounts.google.com/.well-known/openid-configuration";

    private static readonly JsonWebTokenHandler Tokens = new();

    private readonly IRuntimeOptions<ExternalSignInOptions> _settings;
    private readonly ConfigurationManager<OpenIdConnectConfiguration> _keys;
    private readonly ILogger<GoogleSignIn> _logger;

    public GoogleSignIn(IHttpClientFactory http, IRuntimeOptions<ExternalSignInOptions> settings, ILogger<GoogleSignIn> logger)
    {
        _settings = settings;
        _logger = logger;
        _keys = new(DiscoveryAddress, new OpenIdConnectConfigurationRetriever(), new Documents(http));
    }

    public async Task<string?> GetClientIdAsync(CancellationToken cancellationToken = default) =>
        (await _settings.GetAsync(cancellationToken)).Google is { IsConfigured: true } google ? google.ClientId : null;

    public async Task<GoogleIdentity?> VerifyAsync(string idToken, string nonce, CancellationToken cancellationToken = default)
    {
        if (await GetClientIdAsync(cancellationToken) is not { } clientId) return null;

        var result = await Tokens.ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ConfigurationManager = _keys,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidIssuers = ["https://accounts.google.com", "accounts.google.com"],
            ValidAudience = clientId,
        });
        if (!result.IsValid)
        {
            _logger.LogWarning("A Google ID token was refused: {Reason}", result.Exception.GetType().Name);
            return null;
        }

        var token = (JsonWebToken)result.SecurityToken;
        if (Text(token, "nonce") != nonce || Text(token, "email") is not { } email || string.IsNullOrEmpty(token.Subject)) return null;

        return new GoogleIdentity(
            token.Subject, email, token.TryGetPayloadValue<bool>("email_verified", out var verified) && verified,
            Text(token, "hd"), Text(token, "name"), Text(token, "picture"));
    }

    private static string? Text(JsonWebToken token, string claim) =>
        token.TryGetPayloadValue<string>(claim, out var value) && value.Length > 0 ? value : null;

    private sealed class Documents(IHttpClientFactory http) : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel) =>
            http.CreateClient(HttpClientName).GetStringAsync(address, cancel);
    }
}
