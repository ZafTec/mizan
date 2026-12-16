using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Mizan.Api.Authentication;
using Mizan.Api.Authorization;
using Mizan.Application.Interfaces;
using Moq;
using Xunit;

namespace Mizan.Tests.Authentication;

/// <summary>
/// #211: each service key reaches only its own service's endpoints, and the shared key keeps a
/// service's work only until that service has a key of its own.
/// </summary>
public class ServiceKeyPolicyTests
{
    private const string Shared = "test-api-key";
    private const string Admin = "test-admin-api-key";
    private const string Telegram = "test-telegram-key";
    private const string Prices = "test-prices-key";

    private static readonly IAuthorizationService Authorization = new ServiceCollection()
        .AddLogging()
        .AddAuthorization(options => options.AddMizanPolicies())
        .BuildServiceProvider()
        .GetRequiredService<IAuthorizationService>();

    private static readonly string[] ServicePolicies =
        [AuthPolicies.McpService, AuthPolicies.TelegramService, AuthPolicies.PricesWorker, AuthPolicies.InternalService];

    [Theory]
    [InlineData(Shared, new[] { AuthPolicies.McpService, AuthPolicies.InternalService })]
    [InlineData(Admin, new[] { AuthPolicies.McpService, AuthPolicies.InternalService })]
    [InlineData(Telegram, new[] { AuthPolicies.TelegramService, AuthPolicies.InternalService })]
    [InlineData(Prices, new[] { AuthPolicies.PricesWorker, AuthPolicies.InternalService })]
    public async Task WithKeysOfTheirOwn_EachKeyReachesOnlyItsService(string key, string[] allowed)
    {
        var principal = await AuthenticateAsync(key, ownKeys: true);

        foreach (var policy in ServicePolicies)
        {
            var result = await Authorization.AuthorizeAsync(principal, policy);
            Assert.True(result.Succeeded == allowed.Contains(policy), $"{policy} for the {key} key");
        }
    }

    [Fact]
    public async Task WithoutKeysOfTheirOwn_TheSharedKeyStillDoesTheBotsAndTheWorkersWork()
    {
        var principal = await AuthenticateAsync(Shared, ownKeys: false);

        foreach (var policy in ServicePolicies)
            Assert.True((await Authorization.AuthorizeAsync(principal, policy)).Succeeded, policy);
    }

    [Fact]
    public async Task ThePricesKey_CannotActForAPerson()
    {
        var result = await AuthenticateResultAsync(Prices, ownKeys: true, ("X-Impersonate-User", Guid.NewGuid().ToString()));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task TheBotsKey_ActsForAPersonButNamesNoConnection()
    {
        var user = Guid.NewGuid();
        var acting = await AuthenticateResultAsync(Telegram, ownKeys: true, ("X-Impersonate-User", user.ToString()));
        Assert.True(acting.Succeeded);
        Assert.Equal(user.ToString(), acting.Principal!.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.True((await Authorization.AuthorizeAsync(acting.Principal, AuthPolicies.UserOrMcp)).Succeeded);
        Assert.False((await Authorization.AuthorizeAsync(acting.Principal, AuthPolicies.McpService)).Succeeded);

        var withGrant = await AuthenticateResultAsync(Telegram, ownKeys: true,
            ("X-Impersonate-User", user.ToString()), (ApiKeyAuthenticationHandler.GrantHeader, Guid.NewGuid().ToString()));
        Assert.False(withGrant.Succeeded);
    }

    private static async Task<ClaimsPrincipal> AuthenticateAsync(string key, bool ownKeys)
    {
        var result = await AuthenticateResultAsync(key, ownKeys);
        Assert.True(result.Succeeded);
        return result.Principal!;
    }

    private static async Task<AuthenticateResult> AuthenticateResultAsync(string key, bool ownKeys, params (string Name, string Value)[] headers)
    {
        var options = new Mock<IOptionsMonitor<ApiKeyAuthenticationSchemeOptions>>();
        options.Setup(x => x.Get(It.IsAny<string>())).Returns(new ApiKeyAuthenticationSchemeOptions
        {
            ApiKey = Shared,
            AdminApiKey = Admin,
            TelegramApiKey = ownKeys ? Telegram : string.Empty,
            PricesApiKey = ownKeys ? Prices : string.Empty,
        });
        var status = new Mock<IUserStatusService>();
        status.Setup(x => x.GetStatusAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccessStatus(true, true, false));
        var handler = new ApiKeyAuthenticationHandler(
            options.Object, NullLoggerFactory.Instance, UrlEncoder.Default, status.Object, Mock.Of<IMizanDbContext>());
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Api-Key"] = key;
        foreach (var (name, value) in headers) context.Request.Headers[name] = value;
        await handler.InitializeAsync(new AuthenticationScheme("ApiKey", null, typeof(ApiKeyAuthenticationHandler)), context);
        return await handler.AuthenticateAsync();
    }
}
