using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>Deleting the account is final: the person is signed out everywhere and their log goes with them.</summary>
[Collection("ApiIntegration")]
public class AccountDeletionTests
{
    private readonly ApiTestFixture _fixture;

    public AccountDeletionTests(ApiTestFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task DeletingTheAccount_SignsOutEverySession_AndRemovesThePersonAndTheirLog()
    {
        // No reset: the achievement evaluator caches the catalog, and a truncated catalog would fail the first unlock.
        var id = Guid.NewGuid();
        var email = $"gone-{id:N}@example.com";
        await _fixture.SeedUserAsync(id, email);
        var client = _fixture.CreateAuthenticatedClient(id, email);
        var other = _fixture.CreateAuthenticatedClient(id, email);
        var logged = await client.PostAsJsonAsync("/api/BodyMeasurements", new { date = "2026-10-10", weightKg = 74.2 });
        logged.IsSuccessStatusCode.Should().BeTrue(await logged.Content.ReadAsStringAsync());

        var deleted = await client.DeleteAsync("/api/Auth/account");

        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync("/api/Auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await other.GetAsync("/api/Auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "every session ends, not only the one that asked");
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.Users.AnyAsync(u => u.Id == id)).Should().BeFalse();
        (await db.BodyMeasurements.AnyAsync(m => m.UserId == id)).Should().BeFalse();
        (await db.UserSessions.AnyAsync(s => s.UserId == id)).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SomeoneWhoSentOrAnsweredAHouseholdInvitation_CanDeleteTheirAccount(bool inviterLeaves)
    {
        var (inviter, inviterEmail) = await PersonAsync("inviter");
        var (guest, guestEmail) = await PersonAsync("guest");
        using var inviterClient = _fixture.CreateAuthenticatedClient(inviter, inviterEmail);
        using var guestClient = _fixture.CreateAuthenticatedClient(guest, guestEmail);
        var household = await (await inviterClient.PostAsJsonAsync("/api/Households", new { Name = "Home" })).Content.ReadFromJsonAsync<Guid>();
        var invited = await inviterClient.PostAsJsonAsync($"/api/Households/{household}/invitations", new { Email = guestEmail, Role = "member" });
        invited.IsSuccessStatusCode.Should().BeTrue(await invited.Content.ReadAsStringAsync());
        using (var lookup = _fixture.Services.CreateScope())
        {
            var invitation = await lookup.ServiceProvider.GetRequiredService<MizanDbContext>().HouseholdInvitations.SingleAsync(i => i.InvitedUserId == guest);
            var answered = await guestClient.PostAsJsonAsync($"/api/Households/invitations/{invitation.Id}/respond", new { Action = "accept" });
            answered.IsSuccessStatusCode.Should().BeTrue(await answered.Content.ReadAsStringAsync());
        }

        var deleted = await (inviterLeaves ? inviterClient : guestClient).DeleteAsync("/api/Auth/account");

        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent, await deleted.Content.ReadAsStringAsync());
        var (gone, stays) = inviterLeaves ? (inviter, guest) : (guest, inviter);
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.Users.AnyAsync(u => u.Id == gone)).Should().BeFalse();
        (await db.Users.AnyAsync(u => u.Id == stays)).Should().BeTrue();
        (await db.HouseholdInvitations.AnyAsync(i => i.InvitedUserId == gone || i.InvitedByUserId == gone)).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletingAnAccount_ErasesTheirRecipesAndFoods_AndLeavesTheNameInSomeoneElsesPlan(bool byAdministrator)
    {
        var (cook, cookEmail) = await PersonAsync("cook");
        var (friend, _) = await PersonAsync("friend");
        using var client = _fixture.CreateAuthenticatedClient(cook, cookEmail);
        var recipe = new Recipe { Id = Guid.NewGuid(), UserId = cook, Title = "Shiro", IsPublic = true };
        var food = new Food { Id = Guid.NewGuid(), UserId = cook, Name = "Ayib", CaloriesPer100g = 100m };
        MealPlan PlanOf(Guid owner) => new()
        {
            Id = Guid.NewGuid(),
            UserId = owner,
            Name = "Week",
            StartDate = new DateOnly(2026, 10, 12),
            Entries =
            [
                new PlanEntry { Id = Guid.NewGuid(), Kind = PlanEntryKind.Recipe, RecipeId = recipe.Id, Servings = 1m, SortOrder = 0 },
                new PlanEntry { Id = Guid.NewGuid(), Kind = PlanEntryKind.Food, FoodId = food.Id, Grams = 50m, SortOrder = 1 },
            ],
        };
        var (own, friends) = (PlanOf(cook), PlanOf(friend));
        using (var seed = _fixture.Services.CreateScope())
        {
            var context = seed.ServiceProvider.GetRequiredService<MizanDbContext>();
            context.AddRange(recipe, food, own, friends);
            await context.SaveChangesAsync();
        }

        HttpResponseMessage deleted;
        if (byAdministrator)
        {
            var admin = Guid.NewGuid();
            var adminEmail = $"admin-{admin:N}@example.com";
            await _fixture.SeedUserAsync(admin, adminEmail, role: "admin");
            using var adminClient = _fixture.CreateAuthenticatedClient(admin, adminEmail, "admin");
            deleted = await adminClient.DeleteAsync($"/api/admin/users/{cook}");
        }
        else
        {
            deleted = await client.DeleteAsync("/api/Auth/account");
        }

        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent, await deleted.Content.ReadAsStringAsync());
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.Recipes.AnyAsync(r => r.Id == recipe.Id)).Should().BeFalse();
        (await db.Foods.AnyAsync(f => f.Id == food.Id)).Should().BeFalse();
        (await db.MealPlans.AnyAsync(p => p.Id == own.Id)).Should().BeFalse();
        var lines = await db.PlanEntries.Where(e => e.MealPlanId == friends.Id).OrderBy(e => e.SortOrder).ToListAsync();
        lines.Select(e => (e.Kind, e.Text)).Should().Equal((PlanEntryKind.Text, "Shiro"), (PlanEntryKind.Text, "Ayib"));
    }

    private async Task<(Guid Id, string Email)> PersonAsync(string name)
    {
        var id = Guid.NewGuid();
        var email = $"{name}-{id:N}@example.com";
        await _fixture.SeedUserAsync(id, email);
        return (id, email);
    }
}
