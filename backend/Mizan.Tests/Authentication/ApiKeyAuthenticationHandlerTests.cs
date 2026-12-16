using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Mizan.Api.Authentication;
using Mizan.Application.Interfaces;
using Moq;
using Xunit;

namespace Mizan.Tests.Authentication;

public class ApiKeyAuthenticationHandlerTests
{
    private readonly Mock<IOptionsMonitor<ApiKeyAuthenticationSchemeOptions>> _options;
    private readonly Mock<ILoggerFactory> _loggerFactory;
    private readonly Mock<UrlEncoder> _encoder;
    private readonly Mock<IUserStatusService> _userStatusService;
    private readonly ApiKeyAuthenticationHandler _handler;

    public ApiKeyAuthenticationHandlerTests()
    {
        _options = new Mock<IOptionsMonitor<ApiKeyAuthenticationSchemeOptions>>();
        _options.Setup(x => x.Get(It.IsAny<string>())).Returns(new ApiKeyAuthenticationSchemeOptions
        {
            ApiKey = "test-api-key",
            AdminApiKey = "test-admin-api-key"
        });

        _loggerFactory = new Mock<ILoggerFactory>();
        _loggerFactory.Setup(x => x.CreateLogger(It.IsAny<string>())).Returns(Mock.Of<ILogger>());

        _encoder = new Mock<UrlEncoder>();
        _userStatusService = new Mock<IUserStatusService>();

        _handler = new ApiKeyAuthenticationHandler(
            _options.Object,
            _loggerFactory.Object,
            _encoder.Object,
            _userStatusService.Object,
            Mock.Of<IMizanDbContext>());
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ReturnsSuccess_WhenApiKeyIsValid()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Api-Key"] = "test-api-key";
        await _handler.InitializeAsync(new AuthenticationScheme("ApiKey", null, typeof(ApiKeyAuthenticationHandler)), context);

        // Act
        var result = await _handler.AuthenticateAsync();

        // Assert
        Assert.True(result.Succeeded);
        Assert.Equal("service", result.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value);
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ReturnsFail_WhenApiKeyIsInvalid()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Api-Key"] = "wrong-key";
        await _handler.InitializeAsync(new AuthenticationScheme("ApiKey", null, typeof(ApiKeyAuthenticationHandler)), context);

        // Act
        var result = await _handler.AuthenticateAsync();

        // Assert
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ReturnsSuccessWithImpersonation_WhenUserValid()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Api-Key"] = "test-api-key";
        context.Request.Headers["X-Impersonate-User"] = userId.ToString();

        _userStatusService.Setup(x => x.GetStatusAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccessStatus(true, true, false));

        await _handler.InitializeAsync(new AuthenticationScheme("ApiKey", null, typeof(ApiKeyAuthenticationHandler)), context);

        // Act
        var result = await _handler.AuthenticateAsync();

        // Assert
        Assert.True(result.Succeeded);
        Assert.Equal(userId.ToString(), result.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.Equal("service_impersonation", result.Principal?.FindFirst("type")?.Value);
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ActsForAnAdminAsAnOrdinaryUser_WithTheRegularKey()
    {
        var userId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Api-Key"] = "test-api-key";
        context.Request.Headers["X-Impersonate-User"] = userId.ToString();
        _userStatusService.Setup(x => x.GetStatusAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccessStatus(true, true, false, "admin"));
        await _handler.InitializeAsync(new AuthenticationScheme("ApiKey", null, typeof(ApiKeyAuthenticationHandler)), context);

        var result = await _handler.AuthenticateAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(userId.ToString(), result.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.False(result.Principal?.IsInRole("admin"));
        Assert.True(result.Principal?.IsInRole("user"));
    }

    [Theory]
    [InlineData("admin", true, "admin")]
    [InlineData("admin", false, "user")]
    [InlineData("Admin", false, "user")]
    [InlineData("trainer", false, "trainer")]
    [InlineData("trainer", true, "trainer")]
    [InlineData("user", false, "user")]
    public void ServiceRole_CarriesAdminOnlyWithTheAdminKey(string accountRole, bool adminKey, string expected) =>
        Assert.Equal(expected, ApiKeyAuthenticationHandler.ServiceRole(accountRole, adminKey));

    [Fact]
    public async Task HandleAuthenticateAsync_AllowsAdminImpersonationWithAdminKey()
    {
        var userId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Api-Key"] = "test-admin-api-key";
        context.Request.Headers["X-Impersonate-User"] = userId.ToString();
        _userStatusService.Setup(x => x.GetStatusAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccessStatus(true, true, false, "admin"));
        await _handler.InitializeAsync(new AuthenticationScheme("ApiKey", null, typeof(ApiKeyAuthenticationHandler)), context);

        var result = await _handler.AuthenticateAsync();

        Assert.True(result.Succeeded);
        Assert.True(result.Principal?.IsInRole("admin"));
    }

    /// <summary>
    /// #214: an impersonated call is logged at Debug with the user and the role, and never with the
    /// claim values, which hold grant scopes and household ids.
    /// </summary>
    [Fact]
    public async Task AnImpersonatedCall_IsLoggedWithoutItsClaims()
    {
        var userId = Guid.NewGuid();
        var lines = new List<(LogLevel Level, string Text)>();
        var factory = new Mock<ILoggerFactory>();
        factory.Setup(x => x.CreateLogger(It.IsAny<string>())).Returns(new ListLogger(lines));
        var handler = new ApiKeyAuthenticationHandler(_options.Object, factory.Object, _encoder.Object, _userStatusService.Object, Mock.Of<IMizanDbContext>());
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Api-Key"] = "test-api-key";
        context.Request.Headers["X-Impersonate-User"] = userId.ToString();
        _userStatusService.Setup(x => x.GetStatusAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccessStatus(true, true, false));
        await handler.InitializeAsync(new AuthenticationScheme("ApiKey", null, typeof(ApiKeyAuthenticationHandler)), context);

        var result = await handler.AuthenticateAsync();

        Assert.True(result.Succeeded);
        var line = Assert.Single(lines, l => l.Text.Contains(userId.ToString()));
        Assert.Equal(LogLevel.Debug, line.Level);
        Assert.DoesNotContain("=", line.Text);
        Assert.DoesNotContain("service_impersonation", line.Text);
    }

    private sealed class ListLogger(List<(LogLevel Level, string Text)> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => lines.Add((logLevel, formatter(state, exception)));
    }
}
