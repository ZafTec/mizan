using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Mizan.Application.Ai;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Infrastructure.Data;
using Mizan.Infrastructure.Outbox;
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

    [Fact]
    public async Task DeletingAnAccountWithAPaidPlan_EndsThePlanAtOnce_AndPaddlesReportOfItIsAccepted()
    {
        var (id, email) = await PersonAsync("subscriber");
        var subscription = $"sub_{id:N}";
        _fixture.Paddle.Reset();
        _fixture.Paddle.SeedSubscription(subscription, $"ctm_{id:N}", "pri_monthly");
        await _fixture.GrantProWithPaddleAsync(id, $"ctm_{id:N}", subscription);
        using var client = _fixture.CreateAuthenticatedClient(id, email);

        // Paddle being down does not stop the deletion, and the cancellation is not lost.
        _fixture.Paddle.FailNext();
        (await client.DeleteAsync("/api/Auth/account")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await _fixture.DrainOutboxAsync();
        _fixture.Paddle.Subscriptions[subscription].Status.Should().Be("active");

        var state = _fixture.Paddle.Subscriptions[subscription];
        _fixture.Paddle.Reset();
        _fixture.Paddle.Subscriptions[subscription] = state;
        await RetryNowAsync(OutboxJobTypes.SubscriptionCancel, subscription);
        _fixture.Paddle.Subscriptions[subscription].Status.Should().Be("canceled");

        var body = JsonSerializer.Serialize(new
        {
            event_id = $"evt_{Guid.NewGuid():N}",
            event_type = "subscription.canceled",
            data = new { id = subscription, customer_id = $"ctm_{id:N}", status = "canceled", custom_data = new { product = "mizan", user_id = id } }
        });
        using var paddle = _fixture.CreateClient();
        (await PaddleWebhookTests.PostAsync(paddle, body, PaddleWebhookTests.Sign(body, ApiTestFixture.PaddleWebhookSecret)))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        _fixture.Paddle.Reset();
    }

    [Fact]
    public async Task APlanPaddleAlreadyEnded_LeavesNothingToRetry()
    {
        var (id, email) = await PersonAsync("ended");
        var subscription = $"sub_{id:N}";
        _fixture.Paddle.Reset();
        await _fixture.GrantProWithPaddleAsync(id, $"ctm_{id:N}", subscription);
        _fixture.Paddle.RefuseNext("subscription_is_canceled_action_invalid", "The subscription is canceled.");
        using var client = _fixture.CreateAuthenticatedClient(id, email);

        (await client.DeleteAsync("/api/Auth/account")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await _fixture.DrainOutboxAsync();

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.OutboxJobs.SingleAsync(j => j.DedupeKey == $"subscription-cancel:{subscription}")).Status.Should().Be(OutboxJobStatus.Succeeded);
        _fixture.Paddle.Reset();
    }

    [Fact]
    public async Task DeletingAnAccount_DeletesTheirPhotos_ButNotOneSomeoneElseShows()
    {
        var store = new PhotoStore();
        using var factory = _fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IStorageService>();
            services.AddSingleton<IStorageService>(store);
        }));
        var (cook, _) = await PersonAsync("photographer");
        var (friend, _) = await PersonAsync("admirer");
        string Stored(string folder)
        {
            var key = $"{folder}/2026/12/{Guid.NewGuid():N}.jpg";
            store.Files[key] = [1];
            return key;
        }
        var (avatar, own, shared, meal, chat, shipped) =
            (Stored("avatars"), Stored("recipes"), Stored("recipes"), Stored("meals"), Stored("meals"), Stored("exercises"));
        using (var seed = factory.Services.CreateScope())
        {
            var context = seed.ServiceProvider.GetRequiredService<MizanDbContext>();
            (await context.Users.SingleAsync(u => u.Id == cook)).Image = PhotoStore.Base + avatar;
            context.AddRange(
                new Recipe { Id = Guid.NewGuid(), UserId = cook, Title = "Shiro", ImageUrl = PhotoStore.Base + own },
                new Recipe { Id = Guid.NewGuid(), UserId = cook, Title = "Misir", ImageUrl = PhotoStore.Base + shared },
                new Recipe { Id = Guid.NewGuid(), UserId = cook, Title = "Tibs", ImageUrl = PhotoStore.Base + shipped },
                new Recipe { Id = Guid.NewGuid(), UserId = friend, Title = "Misir, copied", ImageUrl = PhotoStore.Base + shared },
                new AiChatThread
                {
                    Id = Guid.NewGuid(),
                    UserId = cook,
                    Messages = [new AiChatMessage { Id = Guid.NewGuid(), Role = AiChatRole.User, Content = "What is this?", ImageUrl = PhotoStore.Base + chat }],
                });
            await seed.ServiceProvider.GetRequiredService<IOutbox>().ScheduleAsync(
                OutboxJobTypes.AnalysisPhotoExpiry, new AnalysisPhotoExpiry(meal, cook), DateTime.UtcNow.AddDays(30), $"analysis-photo:{meal}");
            await context.SaveChangesAsync();
            await seed.ServiceProvider.GetRequiredService<AccountRemoval>()
                .RemoveAsync(await context.Users.SingleAsync(u => u.Id == cook), CancellationToken.None);
        }

        store.Files.Keys.Should().HaveCount(6, "the files go after the deletion is saved, not during it");
        await DrainAsync(factory.Services);

        store.Files.Keys.Should().BeEquivalentTo([shared, shipped]);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.OutboxJobs.AnyAsync(j => j.DedupeKey == $"analysis-photo:{meal}")).Should().BeFalse();
    }

    [Fact]
    public async Task ReplacingARecipesPhoto_OrDeletingTheRecipe_DeletesTheOldFile()
    {
        var store = new PhotoStore();
        using var factory = _fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IStorageService>();
            services.AddSingleton<IStorageService>(store);
        }));
        var (cook, email) = await PersonAsync("replacer");
        var (first, second) = ($"recipes/2026/12/{Guid.NewGuid():N}.jpg", $"recipes/2026/12/{Guid.NewGuid():N}.jpg");
        store.Files[first] = store.Files[second] = [1];
        var recipe = new Recipe { Id = Guid.NewGuid(), UserId = cook, Title = "Shiro", Servings = 2, ImageUrl = PhotoStore.Base + first };
        using (var seed = factory.Services.CreateScope())
        {
            var context = seed.ServiceProvider.GetRequiredService<MizanDbContext>();
            context.Add(recipe);
            await context.SaveChangesAsync();
        }
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", _fixture.CreateAuthenticatedClient(cook, email).DefaultRequestHeaders.GetValues("Cookie"));

        var updated = await client.PutAsJsonAsync($"/api/Recipes/{recipe.Id}", new
        {
            recipe.Id,
            recipe.Title,
            recipe.Servings,
            ImageUrl = PhotoStore.Base + second,
            Ingredients = new[] { new { IngredientText = "Shiro powder" } },
        });
        updated.IsSuccessStatusCode.Should().BeTrue(await updated.Content.ReadAsStringAsync());
        await DrainAsync(factory.Services);
        store.Files.Keys.Should().Equal(second);

        var deleted = await client.DeleteAsync($"/api/Recipes/{recipe.Id}");
        deleted.IsSuccessStatusCode.Should().BeTrue(await deleted.Content.ReadAsStringAsync());
        await DrainAsync(factory.Services);
        store.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task ContactMessagesAndTheEmailLog_AreDeletedOnceTheirPeriodIsOver()
    {
        var now = DateTime.UtcNow;
        ContactSubmission Contact(DateTime at) => new() { Id = Guid.NewGuid(), Name = "A", Email = "a@example.com", Subject = "Hello", Message = "Hi", IpHash = "x", CreatedAt = at };
        EmailMessage Email(DateTime at) => new() { Id = Guid.NewGuid(), ToAddress = "a@example.com", Subject = "Hello", Kind = EmailKinds.AuthReset, CreatedAt = at };
        var (oldContact, contact) = (Contact(now.AddMonths(-24).AddDays(-1)), Contact(now.AddMonths(-24).AddDays(1)));
        var (oldEmail, mail) = (Email(now.AddMonths(-12).AddDays(-1)), Email(now.AddMonths(-12).AddDays(1)));
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        db.AddRange(oldContact, contact, oldEmail, mail);
        await db.SaveChangesAsync();

        await _fixture.Services.GetServices<IHostedService>().OfType<RecordRetentionService>().Single().RunOnceAsync(now, CancellationToken.None);

        (await db.ContactSubmissions.Where(c => c.Id == oldContact.Id || c.Id == contact.Id).Select(c => c.Id).ToListAsync()).Should().Equal(contact.Id);
        (await db.EmailMessages.Where(m => m.Id == oldEmail.Id || m.Id == mail.Id).Select(m => m.Id).ToListAsync()).Should().Equal(mail.Id);
    }

    private static async Task DrainAsync(IServiceProvider services)
    {
        var dispatcher = services.GetServices<IHostedService>().OfType<OutboxDispatcher>().Single();
        for (var pass = 0; pass < 20 && await dispatcher.RunOnceAsync(CancellationToken.None); pass++) { }
    }

    /// <summary>Skips the wait before a failed job's next attempt.</summary>
    private async Task RetryNowAsync(string type, string subject)
    {
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.OutboxJobs.Where(j => j.Type == type && j.DedupeKey!.EndsWith(subject) && j.Status == OutboxJobStatus.Failed)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.RunAfter, DateTime.UtcNow.AddMinutes(-1)))).Should().Be(1);
        await _fixture.DrainOutboxAsync();
    }

    private async Task<(Guid Id, string Email)> PersonAsync(string name)
    {
        var id = Guid.NewGuid();
        var email = $"{name}-{id:N}@example.com";
        await _fixture.SeedUserAsync(id, email);
        return (id, email);
    }
}
