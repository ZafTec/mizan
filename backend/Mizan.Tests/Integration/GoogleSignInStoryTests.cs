using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>Our own app trades the ID token Google gave it for Mizan's tokens, with no browser in between.</summary>
[Collection("ApiIntegration")]
public class GoogleSignInStoryTests
{
    private const string GoogleClient = "web-client.apps.googleusercontent.com";
    private readonly ApiTestFixture _fixture;

    public GoogleSignInStoryTests(ApiTestFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task APersonNewToMizan_GetsAnAccount_AndComesBackToItEvenAfterTheirEmailChanges()
    {
        await TurnOnGoogleAsync();

        var first = await TokensAsync(await SignInAsync());
        var me = await MeAsync(first);
        me.GetProperty("email").GetString().Should().Be("sam@gmail.com");
        me.GetProperty("name").GetString().Should().Be("Sam");

        var second = await TokensAsync(await SignInAsync(new() { ["email"] = "sam.new@gmail.com" }));
        (await MeAsync(second)).GetProperty("id").GetGuid().Should().Be(me.GetProperty("id").GetGuid());

        await InDatabaseAsync(async db =>
        {
            (await db.OAuthGrants.CountAsync(g => g.RevokedAt == null)).Should().Be(1, "the app is one connection however often it signs in");
            var details = await db.AuditLogs.Where(a => a.Action == "SignInWithGoogleCommand").Select(a => a.Details ?? "").ToListAsync();
            details.Should().HaveCount(2).And.OnlyContain(d => d.Contains("mizan-android") && !d.Contains("eyJ"));
        });
    }

    [Theory]
    [InlineData("pat@gmail.com", null, true)]
    [InlineData("pat@company.example", "company.example", true)]
    // Google checked this mailbox once; whoever holds it now may be someone else.
    [InlineData("pat@elsewhere.example", null, false)]
    public async Task AnAccountWithTheSameEmail_OpensOnlyWhenGoogleRunsTheMailbox(string email, string? domain, bool opens)
    {
        await TurnOnGoogleAsync();
        var existing = Guid.NewGuid();
        await _fixture.SeedUserAsync(existing, email);

        var answer = await SignInAsync(new() { ["email"] = email, ["hd"] = domain });

        if (opens)
        {
            (await MeAsync(await TokensAsync(answer))).GetProperty("id").GetGuid().Should().Be(existing);
        }
        else
        {
            await RefusedAsync(answer, HttpStatusCode.Forbidden, "access_denied");
            await InDatabaseAsync(async db => (await db.ExternalLogins.AnyAsync()).Should().BeFalse());
        }
    }

    [Fact]
    public async Task APasswordSetBeforeTheEmailWasConfirmed_StopsWorkingOnceItsOwnerSignsIn()
    {
        await TurnOnGoogleAsync();
        using var stranger = _fixture.CreateClient();
        var account = new { email = "sam@gmail.com", password = "Strangers-Passw0rd!", name = "Not Sam" };
        (await stranger.PostAsJsonAsync("/api/auth/register", account)).EnsureSuccessStatusCode();

        await TokensAsync(await SignInAsync());

        (await stranger.PostAsJsonAsync("/api/auth/login", new { account.email, account.password }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ATokenThatIsNotForThisSignIn_IsRefused()
    {
        await TurnOnGoogleAsync();
        using var stranger = RSA.Create(2048);

        HttpResponseMessage[] answers =
        [
            await SignInAsync(new() { ["aud"] = "another-app.apps.googleusercontent.com" }),
            await SignInAsync(new() { ["iss"] = "https://accounts.evil.example" }),
            await SignInAsync(new() { ["exp"] = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds() }),
            await SignInAsync(new() { ["nonce"] = "a-token-taken-from-another-sign-in" }),
            await SignInAsync(new() { ["nonce"] = null }),
            await SignInAsync(new() { ["email_verified"] = false }),
            await SignInAsync(signedBy: new RsaSecurityKey(stranger) { KeyId = "google-1" }),
        ];

        foreach (var answer in answers) await RefusedAsync(answer, HttpStatusCode.BadRequest, "invalid_grant");
        await InDatabaseAsync(async db => (await db.ExternalLogins.AnyAsync()).Should().BeFalse());
    }

    [Fact]
    public async Task OnlyMizansOwnApps_MaySignInThisWay()
    {
        await TurnOnGoogleAsync();
        await RefusedAsync(await SignInAsync(clientId: "https://app.example.com/client.json"), HttpStatusCode.BadRequest, "unauthorized_client");
    }

    [Fact]
    public async Task ABannedPerson_IsToldWhy()
    {
        await TurnOnGoogleAsync();
        await TokensAsync(await SignInAsync());
        await InDatabaseAsync(db => db.Users.Where(u => u.Email == "sam@gmail.com")
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Banned, true).SetProperty(x => x.BanReason, "Spam")));

        var error = await RefusedAsync(await SignInAsync(), HttpStatusCode.Forbidden, "access_denied");
        error.GetProperty("error_description").GetString().Should().Be("Spam");
    }

    [Fact]
    public async Task WhileGoogleIsOff_TheAppIsToldSo_AndNoTokenWorks()
    {
        await _fixture.ResetDatabaseAsync();
        (await ClientIdAsync()).Should().BeNull();
        await RefusedAsync(await SignInAsync(), HttpStatusCode.BadRequest, "invalid_grant");

        await TurnOnGoogleAsync();
        (await ClientIdAsync()).Should().Be(GoogleClient);
    }

    private async Task TurnOnGoogleAsync()
    {
        await _fixture.ResetDatabaseAsync();
        var id = Guid.NewGuid();
        await _fixture.SeedUserAsync(id, "admin@example.com", role: "admin");
        using var admin = _fixture.CreateAuthenticatedClient(id, "admin@example.com", "admin");
        foreach (var (key, value) in new[] { ("ClientId", GoogleClient), ("ClientSecret", "test-secret") })
        {
            var saved = await admin.PutAsJsonAsync($"/api/admin/settings/Authentication.Google.{key}", new { value });
            saved.IsSuccessStatusCode.Should().BeTrue(await saved.Content.ReadAsStringAsync());
        }
    }

    /// <summary>What the app does: a nonce made from a verifier only it holds, then the token for that nonce.</summary>
    private async Task<HttpResponseMessage> SignInAsync(
        Dictionary<string, object?>? change = null, SecurityKey? signedBy = null, string clientId = "mizan-android")
    {
        var verifier = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var nonce = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        using var http = _fixture.CreateClient();
        return await http.PostAsync("/api/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["client_id"] = clientId,
            ["assertion"] = _fixture.Google.IdToken(GoogleClient, nonce, change, signedBy),
            ["code_verifier"] = verifier,
            ["time_zone"] = "Africa/Addis_Ababa",
        }));
    }

    private static async Task<string> TokensAsync(HttpResponseMessage answer)
    {
        answer.StatusCode.Should().Be(HttpStatusCode.OK, await answer.Content.ReadAsStringAsync());
        return (await answer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString()!;
    }

    private static async Task<JsonElement> RefusedAsync(HttpResponseMessage answer, HttpStatusCode status, string error)
    {
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>();
        answer.StatusCode.Should().Be(status, body.GetRawText());
        body.GetProperty("error").GetString().Should().Be(error);
        return body;
    }

    private async Task<JsonElement> MeAsync(string accessToken)
    {
        using var http = _fixture.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await http.GetFromJsonAsync<JsonElement>("/api/Users/me");
    }

    private async Task<string?> ClientIdAsync()
    {
        using var http = _fixture.CreateClient();
        return (await http.GetFromJsonAsync<JsonElement>("/api/Auth/sign-in-options")).GetProperty("googleClientId").GetString();
    }

    private async Task InDatabaseAsync(Func<MizanDbContext, Task> work)
    {
        using var scope = _fixture.Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<MizanDbContext>());
    }
}
