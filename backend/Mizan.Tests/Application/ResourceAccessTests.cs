using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Services;
using Mizan.Domain.Ai;
using Moq;
using Xunit;

namespace Mizan.Tests.Application;

/// <summary>#211: the one access check handlers call, for owner, administrator, household and coach.</summary>
public class ResourceAccessTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Someone = Guid.NewGuid();

    private static (ResourceAccess Access, Mock<IHouseholdAccess> Households, Mock<IDataAccessPolicy> Policy) Build(params string[] roles)
    {
        var user = new Mock<ICurrentUserService>();
        user.SetupGet(u => u.UserId).Returns(Me);
        user.Setup(u => u.IsInRole(It.IsAny<string>())).Returns<string>(r => roles.Contains(r));
        var households = new Mock<IHouseholdAccess>();
        var policy = new Mock<IDataAccessPolicy>();
        return (new ResourceAccess(user.Object, households.Object, policy.Object), households, policy);
    }

    [Fact]
    public void AnOwnerPasses_AndSomeoneElseIsRefusedWithTheReasonGiven()
    {
        var (access, _, _) = Build("user");

        access.EnsureOwner(Me, "not yours");
        var refused = Assert.Throws<ForbiddenAccessException>(() => access.EnsureOwner(Someone, "not yours"));
        Assert.Equal("not yours", refused.Message);
        Assert.Throws<ForbiddenAccessException>(() => access.EnsureOwner(null, "not yours"));
    }

    [Fact]
    public void AnAdministratorPassesTheOwnerOrAdminCheck_ForSomeoneElsesRecord()
    {
        var (admin, _, _) = Build("admin", "trainer");
        admin.EnsureOwnerOrAdmin(Someone, "not yours");
        admin.EnsureRole("trainer", "coaches only");

        var (user, _, _) = Build("user");
        Assert.Throws<ForbiddenAccessException>(() => user.EnsureOwnerOrAdmin(Someone, "not yours"));
        Assert.Throws<ForbiddenAccessException>(() => user.EnsureRole("trainer", "coaches only"));
    }

    [Fact]
    public async Task AHouseholdOutOfReachIsRefused_AndNoHouseholdPasses()
    {
        var (access, households, _) = Build("user");
        var household = Guid.NewGuid();
        households.Setup(h => h.CanAccessAsync(household, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await access.EnsureHouseholdAsync(null, "not your household", CancellationToken.None);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            access.EnsureHouseholdAsync(household, "not your household", CancellationToken.None));
    }

    [Fact]
    public async Task ACoachReadsOnlyWhatTheClientShares()
    {
        var (access, _, policy) = Build("trainer");
        policy.Setup(p => p.CanReadAsync(Me, Someone, DataAxis.Nutrition, It.IsAny<AccessPurpose>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await access.EnsureCoachReadsAsync(Me, Someone, DataAxis.Nutrition, "not shared", CancellationToken.None);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            access.EnsureCoachReadsAsync(Me, Someone, DataAxis.Training, "not shared", CancellationToken.None));
    }
}
