using Mizan.Application.Interfaces;
using Mizan.Application.Services;
using Moq;

namespace Mizan.Tests.Application;

/// <summary>The shared access check (#211) for handler tests that build a handler by hand.</summary>
internal static class TestAccess
{
    public static IResourceAccess For(IMizanDbContext db, ICurrentUserService user) =>
        new ResourceAccess(user, new HouseholdAccess(db, user), Mock.Of<IDataAccessPolicy>());
}
