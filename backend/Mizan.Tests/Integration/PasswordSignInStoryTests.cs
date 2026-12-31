using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>Our own app signs a person in with their email and password, with no browser in between.</summary>
[Collection("ApiIntegration")]
public class PasswordSignInStoryTests(ApiTestFixture fixture)
{
    private const string Email = "sam@example.test";
    private const string Password = "synthetic-long-password";

    [Fact]
    public async Task APersonRegisters_ConfirmsTheirEmail_AndSignsIn()
    {
        await RegisterAsync();
        await RefusedAsync(await SignInAsync(), HttpStatusCode.Forbidden, "email_not_verified");

        await ConfirmAsync();
        var tokens = await TokensAsync(await SignInAsync(" Sam@Example.test "));

        using var app = App(tokens.Access);
        var me = await app.GetFromJsonAsync<JsonElement>("/api/Users/me");
        me.GetProperty("email").GetString().Should().Be(Email);
        me.GetProperty("timeZoneId").GetString().Should().Be("Africa/Addis_Ababa");
        using var scope = fixture.Services.CreateScope();
        var audit = await scope.ServiceProvider.GetRequiredService<MizanDbContext>().AuditLogs
            .Where(a => a.Action == "SignInWithPasswordCommand").Select(a => a.Details ?? "").ToListAsync();
        audit.Should().NotBeEmpty().And.OnlyContain(d => d.Contains("mizan-android") && !d.Contains(Password));
    }

    [Fact]
    public async Task GuessesInTheApp_LockTheAccountOnTheWebsiteToo()
    {
        await RegisterAsync();
        await ConfirmAsync();

        for (var guess = 0; guess < 5; guess++)
            await RefusedAsync(await SignInAsync(password: "not-the-password"), HttpStatusCode.BadRequest, "invalid_grant");

        await RefusedAsync(await SignInAsync(), HttpStatusCode.TooManyRequests, "account_locked");
        using var browser = fixture.CreateClient();
        (await browser.PostAsJsonAsync("/api/Auth/login", new { Email, Password })).StatusCode
            .Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ANewPassword_SignsEveryPhoneOut(bool forgotten)
    {
        const string replacement = "replacement-long-password";
        await RegisterAsync();
        await ConfirmAsync();
        var tokens = await TokensAsync(await SignInAsync());
        using var phone = App(tokens.Access);
        (await phone.GetAsync("/api/Users/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        using var browser = fixture.CreateClient();
        if (forgotten)
        {
            (await browser.PostAsJsonAsync("/api/Auth/forgot-password", new { Email })).EnsureSuccessStatusCode();
            await fixture.DrainOutboxAsync();
            var token = fixture.Email.LastTokenFor(Email, "reset-password");
            (await browser.PostAsJsonAsync("/api/Auth/reset-password", new { Token = token, Password = replacement })).EnsureSuccessStatusCode();
        }
        else
        {
            using var owner = App((await TokensAsync(await SignInAsync())).Access);
            (await owner.PostAsJsonAsync("/api/Auth/change-password", new { CurrentPassword = Password, NewPassword = replacement }))
                .EnsureSuccessStatusCode();
        }

        (await phone.GetAsync("/api/Users/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var refreshed = await browser.PostAsync("/api/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = "mizan-android",
            ["refresh_token"] = tokens.Refresh,
        }));
        await RefusedAsync(refreshed, HttpStatusCode.BadRequest, "invalid_grant");
        await TokensAsync(await SignInAsync(password: replacement));
    }

    [Fact]
    public async Task OnlyMizansOwnApps_MaySignInThisWay()
    {
        await RegisterAsync();
        await ConfirmAsync();
        await RefusedAsync(
            await SignInAsync(clientId: "https://app.example.com/client.json"), HttpStatusCode.BadRequest, "unauthorized_client");
        await RefusedAsync(await SignInAsync(password: ""), HttpStatusCode.BadRequest, "invalid_request");
    }

    [Fact]
    public async Task ABannedPerson_IsToldWhy_OnlyWithTheRightPassword()
    {
        await RegisterAsync();
        await ConfirmAsync();
        using (var scope = fixture.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<MizanDbContext>().Users.Where(u => u.Email == Email)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Banned, true).SetProperty(x => x.BanReason, "Spam"));
        }

        var error = await RefusedAsync(await SignInAsync(), HttpStatusCode.Forbidden, "access_denied");
        error.GetProperty("error_description").GetString().Should().Be("Spam");
        await RefusedAsync(await SignInAsync(password: "not-the-password"), HttpStatusCode.BadRequest, "invalid_grant");
    }

    private async Task RegisterAsync()
    {
        await fixture.ResetDatabaseAsync();
        fixture.Email.Clear();
        using var http = fixture.CreateClient();
        (await http.PostAsJsonAsync("/api/Auth/register", new { Email, Password, TimeZoneId = "Africa/Addis_Ababa" }))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
    }

    private async Task ConfirmAsync()
    {
        await fixture.DrainOutboxAsync();
        using var http = fixture.CreateClient();
        (await http.PostAsJsonAsync("/api/Auth/verify-email", new { Token = fixture.Email.LastTokenFor(Email, "verifyemail") }))
            .EnsureSuccessStatusCode();
    }

    private async Task<HttpResponseMessage> SignInAsync(
        string email = Email, string password = Password, string clientId = "mizan-android")
    {
        using var http = fixture.CreateClient();
        return await http.PostAsJsonAsync("/api/oauth/password", new { clientId, email, password });
    }

    private HttpClient App(string accessToken)
    {
        var http = fixture.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return http;
    }

    private static async Task<(string Access, string Refresh)> TokensAsync(HttpResponseMessage answer)
    {
        answer.StatusCode.Should().Be(HttpStatusCode.OK, await answer.Content.ReadAsStringAsync());
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>();
        return (body.GetProperty("access_token").GetString()!, body.GetProperty("refresh_token").GetString()!);
    }

    private static async Task<JsonElement> RefusedAsync(HttpResponseMessage answer, HttpStatusCode status, string error)
    {
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>();
        answer.StatusCode.Should().Be(status, body.GetRawText());
        body.GetProperty("error").GetString().Should().Be(error);
        return body;
    }
}
