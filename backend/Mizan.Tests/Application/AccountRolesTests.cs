using Mizan.Domain.Entities;
using Mizan.Domain.Users;
using Xunit;

namespace Mizan.Tests.Application;

public class AccountRolesTests
{
    [Theory]
    [InlineData(new string[0], new[] { "user" })]
    [InlineData(new[] { "user" }, new[] { "user" })]
    [InlineData(new[] { "user", "trainer" }, new[] { "trainer" })]
    [InlineData(new[] { "trainer", "admin", "trainer" }, new[] { "admin", "trainer" })]
    [InlineData(new[] { "owner", "Admin" }, new[] { "user" })]
    public void Normalize_KeepsValidRolesOnce_HighestFirst(string[] given, string[] expected) =>
        Assert.Equal(expected, AccountRoles.Normalize(given));

    [Fact]
    public void SetRoles_KeepsTheSingleRoleTheHighest()
    {
        var user = new User();
        user.SetRoles(["trainer", "admin"]);
        Assert.Equal("admin", user.Role);
        Assert.Equal(["admin", "trainer"], user.Roles);
    }
}
