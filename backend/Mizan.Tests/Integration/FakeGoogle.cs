using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Mizan.Infrastructure.Identity;

namespace Mizan.Tests.Integration;

/// <summary>Google as our verifier meets it: published keys, and ID tokens signed with one of them.</summary>
public sealed class FakeGoogle : HttpMessageHandler
{
    private const string KeysAddress = "https://www.googleapis.com/oauth2/v3/certs";
    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "google-1" };

    /// <summary>What an honest token holds; a test changes the claim it is about. A null claim is left out.</summary>
    public string IdToken(string audience, string nonce, IDictionary<string, object?>? change = null, SecurityKey? signedBy = null)
    {
        var claims = new Dictionary<string, object?>
        {
            ["iss"] = "https://accounts.google.com",
            ["aud"] = audience,
            ["sub"] = "1077",
            ["email"] = "sam@gmail.com",
            ["email_verified"] = true,
            ["name"] = "Sam",
            ["nonce"] = nonce,
            ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
        };
        foreach (var (name, value) in change ?? new Dictionary<string, object?>()) claims[name] = value;

        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Claims = claims.Where(c => c.Value is not null).ToDictionary(c => c.Key, c => c.Value!),
            SigningCredentials = new SigningCredentials(signedBy ?? _key, SecurityAlgorithms.RsaSha256),
        });
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var key = _key.Rsa.ExportParameters(false);
        object? answer = request.RequestUri!.ToString() switch
        {
            GoogleSignIn.DiscoveryAddress => new { issuer = "https://accounts.google.com", jwks_uri = KeysAddress },
            KeysAddress => new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "RSA", use = "sig", alg = "RS256", kid = _key.KeyId,
                        n = Base64UrlEncoder.Encode(key.Modulus), e = Base64UrlEncoder.Encode(key.Exponent),
                    },
                },
            },
            _ => null,
        };
        return Task.FromResult(answer is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(answer) });
    }

    // The client factory disposes handlers it rotates out; this one outlives them.
    protected override void Dispose(bool disposing) { }
}
