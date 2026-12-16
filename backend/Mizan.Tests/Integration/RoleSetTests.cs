using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>#211: an account holds a set of roles, so one person can coach and administer.</summary>
[Collection("ApiIntegration")]
public class RoleSetTests(ApiTestFixture fixture)
{
    [Fact]
    public async Task AnAdministratorMakesSomeoneATrainerAndAnAdministrator_AndTheyReachBoth()
    {
        await fixture.ResetDatabaseAsync();
        var adminId = Guid.NewGuid();
        await fixture.SeedUserAsync(adminId, $"admin-{adminId:N}@example.com", role: "admin");
        using var admin = fixture.CreateAuthenticatedClient(adminId, $"admin-{adminId:N}@example.com", "admin");
        var coachId = Guid.NewGuid();
        var coachEmail = $"coach-{coachId:N}@example.com";
        await fixture.SeedUserAsync(coachId, coachEmail);
        using var coach = fixture.CreateAuthenticatedClient(coachId, coachEmail);

        (await coach.GetAsync("/api/Trainers/clients")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await coach.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await admin.PatchAsJsonAsync($"/api/admin/users/{coachId}", new { roles = new[] { "trainer", "admin" } }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await coach.GetAsync("/api/Trainers/clients")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await coach.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await coach.GetFromJsonAsync<JsonElement>("/api/Auth/me");
        me.GetProperty("role").GetString().Should().Be("admin");
        me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).Should().Equal("admin", "trainer");

        var listed = await admin.GetFromJsonAsync<JsonElement>("/api/admin/users?role=trainer");
        listed.GetProperty("items").EnumerateArray().Select(u => u.GetProperty("id").GetGuid()).Should().Contain(coachId);
    }

    [Fact]
    public async Task AnAdministratorCannotDropTheirOwnAdminRole()
    {
        await fixture.ResetDatabaseAsync();
        var adminId = Guid.NewGuid();
        var email = $"admin-{adminId:N}@example.com";
        await fixture.SeedUserAsync(adminId, email, role: "admin");
        using var admin = fixture.CreateAuthenticatedClient(adminId, email, "admin");

        var refused = await admin.PatchAsJsonAsync($"/api/admin/users/{adminId}", new { roles = new[] { "trainer" } });

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PatchAsJsonAsync($"/api/admin/users/{adminId}", new { roles = new[] { "admin", "trainer" } }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ARoleThatDoesNotExist_IsRefused()
    {
        await fixture.ResetDatabaseAsync();
        var adminId = Guid.NewGuid();
        var email = $"admin-{adminId:N}@example.com";
        await fixture.SeedUserAsync(adminId, email, role: "admin");
        using var admin = fixture.CreateAuthenticatedClient(adminId, email, "admin");
        var other = Guid.NewGuid();
        await fixture.SeedUserAsync(other, $"o-{other:N}@example.com");

        (await admin.PatchAsJsonAsync($"/api/admin/users/{other}", new { roles = new[] { "owner" } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AnAccountFromBeforeRoleSets_GetsItsRoleAsASet_OnceOnly()
    {
        await fixture.ResetDatabaseAsync();
        var coachId = Guid.NewGuid();
        await fixture.SeedUserAsync(coachId, $"old-{coachId:N}@example.com", role: "trainer");
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        await db.UserRoleGrants.Where(g => g.UserId == coachId).ExecuteDeleteAsync();

        (await Mizan.Api.DatabaseMigrations.BackfillRoleSetsAsync(db)).Should().Be(1);
        (await Mizan.Api.DatabaseMigrations.BackfillRoleSetsAsync(db)).Should().Be(0);

        (await db.UserRoleGrants.Where(g => g.UserId == coachId).Select(g => g.Role).ToListAsync()).Should().Equal("trainer");
    }
}
