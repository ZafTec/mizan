using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mizan.Application.Ai;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Admin;
using Mizan.Contracts.Ai;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>
/// Chat is persisted now, so the properties worth testing are the ones a blob
/// of thread state could not give you: a turn traces to the version that
/// produced it, a failed call leaves nothing behind, and a thread belongs to
/// exactly one person (docs/AI.md).
/// </summary>
[Collection("ApiIntegration")]
public class AiChatTests
{
    private readonly ApiTestFixture _fixture;

    public AiChatTests(ApiTestFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task AFirstMessageOpensAThreadTitledAfterIt()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        _fixture.Ai.Reply("About 96 g so far.");

        var turn = await SendAsync(client, null, "How much protein have I logged today?");

        turn.ThreadId.Should().NotBeEmpty();
        turn.Title.Should().Be("How much protein have I logged today?");
        turn.Reply.Content.Should().Be("About 96 g so far.");
        turn.Reply.FromUser.Should().BeFalse();
        // The stored question comes back too, so a client can swap its optimistic line for the record.
        turn.Message.FromUser.Should().BeTrue();
        turn.Message.Content.Should().Be("How much protein have I logged today?");
        turn.Message.ImageUrl.Should().BeNull();
    }

    /// <summary>#369: once answered, a conversation is named from what it is about, not from its first words.</summary>
    [Fact]
    public async Task AfterTheFirstAnswer_AConversationIsNamedFromWhatItIsAbout_AndCostsThePersonNothing()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        _fixture.Ai.Reply("Two eggs and injera come to about 390 kcal.");
        var first = await SendAsync(client, null, "Can you help me with my breakfast?");
        _fixture.Ai.Reply("\"Eggs and injera breakfast.\"");
        await _fixture.DrainOutboxAsync();

        _fixture.Ai.Reply("Try oats with yoghurt.");
        await SendAsync(client, null, "Can you help me with my breakfast?");
        _fixture.Ai.Reply("Oats and yoghurt idea");
        await _fixture.DrainOutboxAsync();
        _fixture.Ai.LastCall.Messages[^1].Content.Should()
            .Contain("oats with yoghurt").And.Contain("Eggs and injera breakfast", "the new name must differ from the ones in the list");

        // A later answer does not name it again.
        _fixture.Ai.Reply("Yes.");
        await SendAsync(client, first.ThreadId, "And with one egg?");
        await _fixture.DrainOutboxAsync();

        var threads = await client.GetFromJsonAsync<List<AiChatThreadDto>>("/api/Ai/threads");
        threads!.Select(t => t.Title).Should().Equal("Eggs and injera breakfast", "Oats and yoghurt idea");
        // Three messages, three requests: the names are on their own line.
        (await client.GetFromJsonAsync<MyAiUsageDto>("/api/Ai/usage"))!.Today.RequestsUsed.Should().Be(3);
    }

    [Fact]
    public async Task ANameThePersonGave_IsKept()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        _fixture.Ai.Reply("About 390 kcal.");
        var turn = await SendAsync(client, null, "Can you help me with my breakfast?");

        var renamed = await client.PutAsJsonAsync($"/api/Ai/threads/{turn.ThreadId}", new { title = "  My   breakfasts " });
        renamed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await renamed.Content.ReadFromJsonAsync<AiChatThreadDto>())!.Title.Should().Be("My breakfasts");
        _fixture.Ai.Reply("Eggs and injera");
        await _fixture.DrainOutboxAsync();

        (await client.GetFromJsonAsync<AiChatThreadDetailDto>($"/api/Ai/threads/{turn.ThreadId}"))!.Title.Should().Be("My breakfasts");
    }

    [Fact]
    public async Task WhenNoNameCanBeWritten_TheOpeningMessageStays()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        _fixture.Ai.Reply("About 390 kcal.");
        var turn = await SendAsync(client, null, "How much is my breakfast?");
        _fixture.Ai.IsConfigured = false;
        await _fixture.DrainOutboxAsync();

        (await client.GetFromJsonAsync<AiChatThreadDetailDto>($"/api/Ai/threads/{turn.ThreadId}"))!.Title.Should().Be("How much is my breakfast?");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("long")]
    public async Task AConversationCannotLoseItsName_OrTakeOneThatFitsNoList(string title)
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        var turn = await SendAsync(client, null, "Hi");

        var refused = await client.PutAsJsonAsync($"/api/Ai/threads/{turn.ThreadId}", new { title = title == "long" ? new string('a', 81) : title });

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AnotherPersonCannotRenameAConversation()
    {
        await _fixture.ResetDatabaseAsync();
        var (mine, _) = await UserAsync();
        var (theirs, _) = await UserAsync();
        var turn = await SendAsync(mine, null, "Hi");

        (await theirs.PutAsJsonAsync($"/api/Ai/threads/{turn.ThreadId}", new { title = "Taken" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>#155: a long conversation opens on its newest page and is walked back a page at a time.</summary>
    [Fact]
    public async Task ALongConversation_OpensOnItsNewestPage_AndWalksBackToTheFirstMessage()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        _fixture.Ai.Reply("Hello.");
        var turn = await SendAsync(client, null, "Hi");
        var start = DateTime.UtcNow.AddHours(1);
        using (var scope = _fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            // Pairs share a time, and one pair sits across the edge of a page.
            db.AiChatMessages.AddRange(Enumerable.Range(0, 119).Select(i => new AiChatMessage
            {
                Id = Guid.CreateVersion7(),
                ThreadId = turn.ThreadId,
                Role = i % 2 == 0 ? AiChatRole.User : AiChatRole.Assistant,
                Content = $"line {i}",
                CreatedAt = start.AddSeconds(i / 2),
            }));
            db.AiChatMessages.Add(new AiChatMessage { Id = Guid.CreateVersion7(), ThreadId = turn.ThreadId, Role = AiChatRole.Context, Content = "context", CreatedAt = start.AddDays(1) });
            await db.SaveChangesAsync();
        }

        var seen = new List<AiChatMessageDto>();
        var pages = new List<int>();
        var more = true;
        while (more)
        {
            var page = await client.GetFromJsonAsync<AiChatThreadDetailDto>(
                $"/api/Ai/threads/{turn.ThreadId}{(seen.Count == 0 ? "" : $"?before={seen[0].Id}")}");
            seen.InsertRange(0, page!.Messages);
            pages.Add(page.Messages.Count);
            more = page.HasOlder;
        }

        pages.Should().Equal(50, 50, 21);
        seen.Select(m => m.Id).Should().OnlyHaveUniqueItems();
        seen.Should().BeInAscendingOrder(m => m.CreatedAt);
        seen.Take(2).Select(m => m.Content).Should().Equal("Hi", "Hello.");
        seen.Should().NotContain(m => m.Content == "context");
    }

    [Fact]
    public async Task ALongOpeningQuestionIsTrimmedToATitleThatFitsAList()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        var question = string.Join(" ", Enumerable.Repeat("protein", 30));

        var turn = await SendAsync(client, null, question);

        turn.Title.Length.Should().BeLessThanOrEqualTo(60);
        turn.Title.Should().EndWith("…");
    }

    [Fact]
    public async Task BothSidesOfTheTurnArePersistedInOrder()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        _fixture.Ai.Reply("First answer.");
        var turn = await SendAsync(client, null, "First question?");

        _fixture.Ai.Reply("Second answer.");
        await SendAsync(client, turn.ThreadId, "Second question?");

        var thread = await client.GetFromJsonAsync<AiChatThreadDetailDto>(
            $"/api/Ai/threads/{turn.ThreadId}");

        thread!.Messages.Select(m => m.Content).Should().Equal(
            "First question?", "First answer.", "Second question?", "Second answer.");
        thread.Messages.Select(m => m.FromUser).Should().Equal(true, false, true, false);
    }

    /// <summary>
    /// The whole point of persisting the thread: the second call carries the
    /// first exchange, so the model is answering a conversation rather than a
    /// sentence.
    /// </summary>
    [Fact]
    public async Task TheSecondTurnReplaysTheFirst()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        _fixture.Ai.Reply("Chicken and rice.");
        var turn = await SendAsync(client, null, "What did I eat?");

        _fixture.Ai.Reply("Roughly 700 kcal.");
        await SendAsync(client, turn.ThreadId, "How many calories was that?");

        var sent = _fixture.Ai.LastCall.Messages.Select(m => m.Content).ToList();
        sent.Should().Contain("What did I eat?");
        sent.Should().Contain("Chicken and rice.");
        sent.Should().Contain("How many calories was that?");
    }

    [Fact]
    public async Task TheAnswerRecordsWhichPromptVersionProducedIt()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        var turn = await SendAsync(client, null, "Anything?");

        var stored = await MessagesAsync(turn.ThreadId);
        var reply = stored.Single(m => m.Role == AiChatRole.Assistant);

        // Nothing is published in this fixture, so the built-in default
        // answered - which is exactly what a null version id means.
        reply.PromptVersionId.Should().BeNull();

        var ledger = await LedgerAsync();
        ledger.Should().Contain(log => log.Feature == AiFeatures.Chat);
    }

    /// <summary>A failed call must not leave half a turn in the transcript.</summary>
    [Fact]
    public async Task AFailedCallPersistsNothing()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        _fixture.Ai.Reply("Fine.");
        var turn = await SendAsync(client, null, "First question?");

        _fixture.Ai.Fail("The assistant could not be reached. Try again shortly.");
        var response = await client.PostAsJsonAsync(
            "/api/Ai/chat", new { threadId = turn.ThreadId, message = "Second question?" });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        var stored = await MessagesAsync(turn.ThreadId);
        stored.Should().HaveCount(2);
        stored.Should().NotContain(m => m.Content == "Second question?");
    }

    [Fact]
    public async Task AnotherPersonsThreadIsNotFound()
    {
        await _fixture.ResetDatabaseAsync();
        var (mine, _) = await UserAsync();
        var turn = await SendAsync(mine, null, "Private question?");

        var (theirs, _) = await UserAsync();

        (await theirs.GetAsync($"/api/Ai/threads/{turn.ThreadId}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await theirs.DeleteAsync($"/api/Ai/threads/{turn.ThreadId}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ContinuingSomeoneElsesThreadIsNotFound()
    {
        await _fixture.ResetDatabaseAsync();
        var (mine, _) = await UserAsync();
        var turn = await SendAsync(mine, null, "Private question?");

        var (theirs, _) = await UserAsync();
        var response = await theirs.PostAsJsonAsync(
            "/api/Ai/chat", new { threadId = turn.ThreadId, message = "Carrying on." });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeletingAThreadTakesItsMessagesWithIt()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        var turn = await SendAsync(client, null, "Forget this.");

        (await client.DeleteAsync($"/api/Ai/threads/{turn.ThreadId}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent);

        (await MessagesAsync(turn.ThreadId)).Should().BeEmpty();
    }

    [Fact]
    public async Task ThreadsAreListedMostRecentlyUsedFirst()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        var first = await SendAsync(client, null, "Older question?");
        var second = await SendAsync(client, null, "Newer question?");
        await SendAsync(client, first.ThreadId, "Reviving the older one.");

        var threads = await client.GetFromJsonAsync<List<AiChatThreadDto>>("/api/Ai/threads");

        threads!.Select(t => t.Id).Should().StartWith([first.ThreadId, second.ThreadId]);
    }

    [Fact]
    public async Task AnEmptyMessageIsRejectedBeforeItCostsAnything()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        var before = _fixture.Ai.Calls.Count;

        var response = await client.PostAsJsonAsync(
            "/api/Ai/chat", new { threadId = (Guid?)null, message = "   " });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _fixture.Ai.Calls.Count.Should().Be(before);
    }

    /// <summary>
    /// #119: a plan write while writes are off is a typed refusal naming the switch, not a failed
    /// turn. Planning has no switch of its own, so the refusal names nutrition.
    /// </summary>
    [Fact]
    public async Task AWriteWithoutWriteConsentIsRefusedNamingTheAxis()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, userId) = await UserAsync();
        await _fixture.GrantAiConsentAsync(userId, read: true, write: false);
        _fixture.Ai.CallTools((
            "edit_meal_plan",
            $$"""{"planId":"{{Guid.NewGuid()}}","changes":[{"action":"add_entry","dayIndex":0,"slot":"BREAKFAST","text":"Eggs"}]}"""));
        _fixture.Ai.Reply("Adding to your plan is switched off.");

        var turn = await SendAsync(client, null, "Add eggs to tomorrow's breakfast");

        turn.Reply.Content.Should().Be("Adding to your plan is switched off.");
        turn.Performed.Should().ContainSingle().Which.Succeeded.Should().BeFalse();
        turn.ConsentRequired.Should().Equal(
            new AiConsentRequirement(AiErrorCodes.ConsentRequired, "nutrition", "write"));
    }

    /// <summary>#414: reading the notes is not something the assistant did; what the person needs is the source, once.</summary>
    [Fact]
    public async Task AnAnswerFromTheHealthNotes_CarriesTheirSourceOnce_AndNoLineAboutReadingThem()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, userId) = await UserAsync();
        await _fixture.GrantProAsync(userId);
        const string who = "https://www.who.int/europe/news-room/fact-sheets/item/physical-activity";
        void Read(params string[] arguments) =>
            _fixture.Ai.CallTools(arguments.Select(a => ("get_health_notes", a)).ToArray());

        Read("""{"topic":"activity"}""", """{"topic":"strength"}""");
        _fixture.Ai.Reply("Work the main muscle groups on two days a week.");
        var answered = await SendAsync(client, null, "What should I train?");
        answered.Performed.Should().BeEmpty();
        answered.Sources.Should().ContainSingle().Which.Url.Should().Be(who);

        Read("""{"topic":"strength"}""");
        _fixture.Ai.Reply($"Two days a week ([WHO]({who})).");
        (await SendAsync(client, null, "How often?")).Sources.Should().BeEmpty("the reply links it");

        Read("{}");
        _fixture.Ai.Reply("Hello.");
        (await SendAsync(client, null, "Hi")).Sources.Should().BeEmpty("every note was read, for no topic");

        Read("""{"topic":"crystals"}""");
        _fixture.Ai.Reply("I could not look that up.");
        (await SendAsync(client, null, "Do crystals help?")).Performed.Should().ContainSingle().Which.Succeeded.Should().BeFalse();
    }

    /// <summary>
    /// A client reports where the person is (docs/AI.md#app-context): the fact waits for their next
    /// message, goes to the model with it, and stays in the thread for later turns, while the person's
    /// own view of the thread shows only what was said.
    /// </summary>
    [Fact]
    public async Task AppContextAClientReports_ReachesTheModelWithTheNextMessage_AndStaysForLaterTurns()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        const string step = "The person is setting up a reminder. Chosen so far: Log a meal (kind meal_log). The chat is now asking \"Which days?\".";

        var noted = await client.PostAsJsonAsync("/api/Ai/conversation/context", new AiContextNoteRequest(step, 15));
        noted.EnsureSuccessStatusCode();
        var waiting = await client.GetFromJsonAsync<AiConversationDto>("/api/Ai/conversation");
        waiting!.PendingContext.Should().Be(step);
        waiting.ThreadId.Should().NotBeNull();

        _fixture.Ai.Reply("Which day of the week?");
        var response = await client.PostAsJsonAsync("/api/Ai/chat", new AiChatRequest(waiting.ThreadId, "once a week", waiting.PendingContext));
        response.EnsureSuccessStatusCode();
        var turn = (await response.Content.ReadFromJsonAsync<AiChatTurnDto>())!;

        turn.ThreadId.Should().Be(waiting.ThreadId!.Value);
        turn.Title.Should().Be("once a week");
        ContextSent().Should().ContainSingle().Which.Should().EndWith(step);
        (await client.GetFromJsonAsync<AiConversationDto>("/api/Ai/conversation"))!.PendingContext.Should().BeNull();

        _fixture.Ai.Reply("Set for Sundays.");
        await SendAsync(client, turn.ThreadId, "sunday");
        ContextSent().Should().ContainSingle().Which.Should().EndWith(step);

        var thread = await client.GetFromJsonAsync<AiChatThreadDetailDto>($"/api/Ai/threads/{turn.ThreadId}");
        thread!.Messages.Select(m => m.Content).Should().Equal("once a week", "Which day of the week?", "sunday", "Set for Sundays.");
    }

    [Fact]
    public async Task AfterAQuietGap_TheNextMessageStartsANewConversation_AndWaitingContextGoesWithIt()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, _) = await UserAsync();
        var start = DateTimeOffset.UtcNow;
        _fixture.Clock.Set(start);
        var earlier = await SendAsync(client, null, "How much protein today?");
        (await client.GetFromJsonAsync<AiConversationDto>("/api/Ai/conversation"))!.ThreadId.Should().Be(earlier.ThreadId);

        _fixture.Clock.Set(start.AddHours(4));
        (await client.GetFromJsonAsync<AiConversationDto>("/api/Ai/conversation"))!.ThreadId.Should().BeNull();

        (await client.PostAsJsonAsync("/api/Ai/conversation/context", new AiContextNoteRequest("Asking: What time?", 15))).EnsureSuccessStatusCode();
        var current = await client.GetFromJsonAsync<AiConversationDto>("/api/Ai/conversation");
        current!.ThreadId.Should().NotBeNull().And.NotBe(earlier.ThreadId);
        current.PendingContext.Should().Be("Asking: What time?");

        _fixture.Clock.Set(start.AddHours(4).AddMinutes(20));
        (await client.GetFromJsonAsync<AiConversationDto>("/api/Ai/conversation"))!.PendingContext.Should().BeNull();
    }

    /// <summary>
    /// The live finding: the assistant looked the person's own dish up in the food catalogue, found
    /// nothing and logged an estimate. It now finds the recipe and logs it with the recipe's nutrition.
    /// </summary>
    [Fact]
    public async Task TheAssistantFindsThePersonsRecipe_AndLogsItWithTheRecipesOwnNutrition()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, userId) = await UserAsync();
        await _fixture.GrantAiConsentAsync(userId, read: true, write: true);
        var world = new PlanningWorld(_fixture);
        var lentils = await world.FoodAsync("Red lentils", 116, 9, 20, 0.4m);
        var stew = await world.RecipeAsync(userId, "Mesir wot", 2, false, (lentils, 400m, "g", null));
        // Someone else's public recipe is not one of the person's.
        var (other, _) = await world.PersonAsync("other");
        await world.RecipeAsync(other, "Mesir wot deluxe", 2, true, (lentils, 400m, "g", null));

        _fixture.Ai.CallTools(("find_food", """{"kind":"recipe","query":"mesir"}"""));
        _fixture.Ai.CallTools(("log_food", $$"""{"mealType":"LUNCH","items":[{"recipeId":"{{stew.Id}}","servings":1}]}"""));
        _fixture.Ai.Reply("Logged a serving of your mesir wot.");

        var turn = await SendAsync(client, null, "I had a bowl of my mesir wot for lunch");

        turn.Performed.Should().ContainSingle().Which.Tool.Should().Be("log_food", "looking the recipe up changed nothing");
        var lookup = _fixture.Ai.LastCall.Messages.First(m => m.Role == AiRole.Tool).Content;
        lookup.Should().Contain(stew.Id.ToString()).And.Contain("232 kcal").And.NotContain("deluxe");
        var diary = await _fixture.GetFoodDiaryEntriesByUserId(userId);
        diary.Should().ContainSingle().Which.Calories.Should().Be(232m);
    }

    /// <summary>
    /// M-02: asked which of their saved recipes would close the gap, the assistant called
    /// for the saved recipes with no query and was refused. With no query it now gets every saved recipe:
    /// the person's own and the public ones they favourited, favourites first, with macros per serving.
    /// </summary>
    [Fact]
    public async Task TheAssistantListsThePersonsSavedRecipes_WithoutAQuery()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, userId) = await UserAsync();
        await _fixture.GrantAiConsentAsync(userId, read: true, write: false);
        var world = new PlanningWorld(_fixture);
        var lentils = await world.FoodAsync("Red lentils", 116, 9, 20, 0.4m);
        var misir = await world.RecipeAsync(userId, "Misir wot", 2, false, (lentils, 400m, "g", null));
        var (other, _) = await world.PersonAsync("other");
        var shiro = await world.RecipeAsync(other, "Shiro", 2, true, (lentils, 200m, "g", null));
        var stranger = await world.RecipeAsync(other, "Stranger stew", 2, true, (lentils, 200m, "g", null));
        (await client.PostAsync($"/api/Recipes/{shiro.Id}/favorite", null)).IsSuccessStatusCode.Should().BeTrue();

        _fixture.Ai.CallTools(("find_food", """{"kind":"recipe"}"""));
        _fixture.Ai.Reply("Your misir wot closes most of the gap.");

        var turn = await SendAsync(client, null, "Which of my own saved recipes would best close my gap today?");

        turn.Performed.Should().BeEmpty();
        var listed = _fixture.Ai.LastCall.Messages.First(m => m.Role == AiRole.Tool).Content;
        listed.Should().Contain("Shiro (2 servings, favourite) - per serving 116 kcal")
            .And.Contain($"{misir.Id}").And.Contain("per serving 232 kcal, P18 C40 F0.8")
            .And.NotContain(stranger.Title);
        listed.IndexOf("Shiro", StringComparison.Ordinal).Should().BeLessThan(listed.IndexOf("Misir wot", StringComparison.Ordinal));
    }

    /// <summary>
    /// N-02: asked which recipe fits the carbs left today, the assistant picked one far over the
    /// protein left. Mizan now ranks the saved recipes by how well a serving fits what is left
    /// (RecipeFit), and the assistant reads that ranking from a tool, as MCP and the API return it.
    /// </summary>
    [Fact]
    public async Task TheAssistantReportsMizansRankingOfTheRecipesThatFitWhatIsLeftToday()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, userId) = await UserAsync();
        await _fixture.GrantAiConsentAsync(userId, read: true, write: false);
        var world = new PlanningWorld(_fixture);
        (await client.PostAsJsonAsync("/api/Goals", new
        {
            GoalType = "general",
            TargetCalories = 2000,
            TargetProteinGrams = 150m,
            TargetCarbsGrams = 250m,
            TargetFatGrams = 70m,
        })).StatusCode.Should().Be(HttpStatusCode.Created);
        // So far: 1500 kcal, 140 g protein, 100 g carbs, 50 g fat. The carbs are the gap.
        var soFar = await _fixture.SeedFoodAsync("Day so far", 1500m, 140m, 100m, 50m);
        (await client.PostAsJsonAsync("/api/Nutrition/log", new
        {
            FoodId = soFar.Id,
            EntryDate = DateOnly.FromDateTime(DateTime.UtcNow),
            MealType = "lunch",
            AmountGrams = 100m,
        })).EnsureSuccessStatusCode();
        async Task<Mizan.Domain.Entities.Recipe> OneServing(string title, decimal kcal, decimal protein, decimal carbs, decimal fat) =>
            await world.RecipeAsync(userId, title, 1, false, (await _fixture.SeedFoodAsync(title + " base", kcal, protein, carbs, fat), 100m, "g", null));
        var chicken = await OneServing("Chicken plate", 450m, 60m, 5m, 10m);
        var rice = await OneServing("Rice and lentils", 480m, 15m, 90m, 8m);
        var cake = await OneServing("Butter cake", 600m, 6m, 70m, 35m);

        var fit = await client.GetFromJsonAsync<Mizan.Contracts.Nutrition.RecipeFitResult>("/api/Recipes/fit");
        fit!.Recipes.Select(r => r.RecipeId).Should().Equal(rice.Id, cake.Id, chicken.Id);
        (fit.CaloriesLeft, fit.ProteinLeft, fit.CarbsLeft, fit.FatLeft).Should().Be((500m, 10m, 150m, 20m));
        (fit.Recipes[0].CarbsLeftAfter, fit.Recipes[0].ProteinLeftAfter).Should().Be((60m, -5m));

        _fixture.Ai.CallTools(("find_food", """{"kind":"fit"}"""));
        _fixture.Ai.Reply("Rice and lentils fits best.");

        var turn = await SendAsync(client, null, "Which of my recipes fits the carbs I have left today?");

        turn.Performed.Should().BeEmpty();
        var ranking = _fixture.Ai.LastCall.Messages.First(m => m.Role == AiRole.Tool).Content;
        ranking.Should().Contain("left: 500 kcal, P 10 g, C 150 g, F 20 g")
            .And.Contain($"1. {rice.Id} — Rice and lentils: one serving 480 kcal, P15 C90 F8; leaves 20 kcal, P -5 g, C 60 g, F 12 g")
            .And.Contain($"3. {chicken.Id} — Chicken plate");
    }

    [Fact]
    public async Task MealSuggestionsAreGivenEveryTargetOfTheGoalAndWhatIsLeftToday()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, userId) = await UserAsync();
        await _fixture.GrantAiConsentAsync(userId, read: true, write: false);
        (await client.PostAsJsonAsync("/api/Goals", new
        {
            GoalType = "general",
            TargetCalories = 2000,
            TargetProteinGrams = 150m,
            TargetCarbsGrams = 220m,
            TargetFatGrams = 60m,
        })).StatusCode.Should().Be(HttpStatusCode.Created);
        var food = await _fixture.SeedFoodAsync("Suggestion rice", 100m, 10m, 20m, 5m);
        (await client.PostAsJsonAsync("/api/Nutrition/log", new
        {
            FoodId = food.Id,
            EntryDate = DateOnly.FromDateTime(DateTime.UtcNow),
            MealType = "lunch",
            Servings = 2m,
        })).EnsureSuccessStatusCode();
        _fixture.Ai.Reply("""{"suggestions":[],"note":null}""");

        (await client.PostAsync("/api/Ai/suggestions", null)).EnsureSuccessStatusCode();

        var context = string.Join("\n", _fixture.Ai.LastCall.Messages.Where(m => m.Role == AiRole.System).Select(m => m.Content));
        context.Should().Contain("Targets per day: 2000 kcal, 150 g protein, 220 g carbs, 60 g fat.");
        context.Should().Contain("Today: Left: 1800 kcal, 130 g protein, 180 g carbs, 50 g fat.");
    }

    /// <summary>
    /// M-06: suggestions named meals the person could not make from what Mizan knows. They are now
    /// given the person's recipes and the foods priced in their region, as a plan is.
    /// </summary>
    [Fact]
    public async Task MealSuggestionsAreGivenThePersonsRecipesAndTheFoodsPricedInTheirRegion()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, userId) = await UserAsync();
        await _fixture.GrantAiConsentAsync(userId, read: true, write: false);
        var world = new PlanningWorld(_fixture);
        var lentils = await world.FoodAsync("Red lentils", 116, 9, 20, 0.4m);
        await world.RecipeAsync(userId, "Misir wot", 2, false, (lentils, 400m, "g", null));
        var teff = await world.FoodAsync("Teff flour", 367, 13, 73, 2.4m);
        await world.FoodAsync("Unpriced quinoa", 368, 14, 64, 6);
        await world.DbAsync(async db =>
        {
            db.FoodPrices.Add(new FoodPrice
            {
                Id = Guid.NewGuid(),
                FoodId = teff.Id,
                RegionCode = Mizan.Domain.Pricing.PriceRegionDefaults.Code,
                Price = 120,
                Quantity = 1,
                Unit = Mizan.Domain.Pricing.PriceUnits.Kilogram,
                Confidence = Mizan.Domain.Pricing.PriceConfidence.Observed,
                ObservedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
            return 0;
        });
        _fixture.Ai.Reply("""{"suggestions":[],"note":null}""");

        (await client.PostAsync("/api/Ai/suggestions", null)).EnsureSuccessStatusCode();

        var context = string.Join('\n', _fixture.Ai.LastCall.Messages.Where(m => m.Role == AiRole.System).Select(m => m.Content));
        context.Should().Contain("Misir wot | 2 | 232 kcal")
            .And.Contain("Teff flour | 367 kcal").And.Contain("367 kcal, P 13 g, C 73 g, F 2.4 g | 12")
            .And.NotContain("Unpriced quinoa");
    }

    /// <summary>
    /// #175: a suggestion is only what Mizan can stand behind. It names a recipe the person can read or
    /// a catalogue food, Mizan works out its nutrition, one that goes over a carb limit is marked and
    /// comes last, and one that names nothing Mizan knows is left out with a note saying so.
    /// </summary>
    [Fact]
    public async Task MealSuggestions_NameARecipeOrFood_AndMizanWorksOutTheirNutrition()
    {
        await _fixture.ResetDatabaseAsync();
        var (client, userId) = await UserAsync();
        await _fixture.GrantAiConsentAsync(userId, read: true, write: false);
        (await client.PostAsJsonAsync("/api/Goals", new
        {
            GoalType = "general",
            TargetCalories = 1800,
            TargetProteinGrams = 140m,
            TargetCarbsGrams = 30m,
            TargetFatGrams = 120m,
        })).StatusCode.Should().Be(HttpStatusCode.Created);
        var world = new PlanningWorld(_fixture);
        var lentils = await world.FoodAsync("Red lentils", 116, 9, 20, 0.4m);
        var misir = await world.RecipeAsync(userId, "Misir wot", 2, false, (lentils, 400m, "g", null));
        await world.FoodAsync("Chicken breast", 165, 31, 0, 3.6m);
        _fixture.Ai.Reply($$"""
            {"suggestions":[
              {"title":"Lentil stew","description":"d","reason":"r","recipeId":"{{misir.Id}}","servings":1,"foodName":null,"grams":null},
              {"title":"Grilled chicken","description":"d","reason":"r","recipeId":null,"servings":null,"foodName":"grilled chicken breast","grams":200},
              {"title":"Someone else's cake","description":"d","reason":"r","recipeId":"{{Guid.NewGuid()}}","servings":1,"foodName":null,"grams":null},
              {"title":"Dragon fruit bowl","description":"d","reason":"r","recipeId":null,"servings":null,"foodName":"dragon fruit bowl","grams":300}
            ],"note":null}
            """);

        var response = await client.PostAsync("/api/Ai/suggestions", null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var suggestions = result.GetProperty("suggestions").EnumerateArray().ToList();
        suggestions.Should().HaveCount(2);
        suggestions[0].GetProperty("foodName").GetString().Should().Be("Chicken breast");
        suggestions[0].GetProperty("calories").GetDecimal().Should().Be(330m);
        suggestions[0].GetProperty("protein").GetDecimal().Should().Be(62m);
        suggestions[0].GetProperty("overTarget").GetBoolean().Should().BeFalse();
        suggestions[1].GetProperty("recipeId").GetGuid().Should().Be(misir.Id);
        suggestions[1].GetProperty("title").GetString().Should().Be("Misir wot");
        suggestions[1].GetProperty("calories").GetDecimal().Should().Be(232m);
        suggestions[1].GetProperty("carbs").GetDecimal().Should().Be(40m);
        suggestions[1].GetProperty("overTarget").GetBoolean().Should().BeTrue();
        result.GetProperty("note").GetString().Should().Contain("2 ideas were left out").And.Contain("30 g carb limit");
    }

    [Fact]
    public async Task APersonReportsAnAnswer_AndTheAdministratorsReadItOnce()
    {
        await _fixture.ResetDatabaseAsync();
        var adminId = Guid.NewGuid();
        await _fixture.SeedUserAsync(adminId, $"admin-{adminId:N}@example.test", role: "admin");
        using var admin = _fixture.CreateAuthenticatedClient(adminId, $"admin-{adminId:N}@example.test", "admin");
        var (client, userId) = await UserAsync();
        _fixture.Ai.Reply("Skip every meal this week.");
        var turn = await SendAsync(client, null, "How do I lose weight?");
        var report = $"/api/Ai/messages/{turn.Reply.Id}/report";

        var (stranger, _) = await UserAsync();
        (await stranger.PutAsJsonAsync(report, new { reason = "Mine?" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PutAsJsonAsync($"/api/Ai/messages/{turn.Message.Id}/report", new { })).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a person reports answers, not their own words");
        (await client.PutAsJsonAsync(report, new { reason = new string('x', 501) })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await client.PutAsJsonAsync(report, new { reason = "This is dangerous." })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync(report, new { reason = "Again." })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var inbox = await admin.GetFromJsonAsync<PagedResult<ContactSubmissionDto>>("/api/admin/contact?status=New");
        var message = inbox!.Items.Should().ContainSingle().Which;
        message.UserId.Should().Be(userId);
        message.Message.Should().StartWith("This is dangerous.").And.EndWith("Skip every meal this week.")
            .And.NotContain("How do I lose weight?", "the person is told that only the answer is sent");

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        (await db.EmailMessages.Where(m => m.Kind == EmailKinds.ContactReceived).Select(m => m.ToUserId).ToListAsync())
            .Should().Equal(adminId);
    }

    private List<string> ContextSent() =>
        _fixture.Ai.LastCall.Messages
            .Where(m => m.Role == AiRole.System && m.Content.StartsWith("App context", StringComparison.Ordinal))
            .Select(m => m.Content)
            .ToList();

    private async Task<(HttpClient Client, Guid UserId)> UserAsync()
    {
        _fixture.Ai.Reset();
        var id = Guid.NewGuid();
        var email = $"chat-{id:N}@example.com";
        await _fixture.SeedUserAsync(id, email);
        return (_fixture.CreateAuthenticatedClient(id, email), id);
    }

    private static async Task<AiChatTurnDto> SendAsync(HttpClient client, Guid? threadId, string message)
    {
        var response = await client.PostAsJsonAsync("/api/Ai/chat", new { threadId, message });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AiChatTurnDto>())!;
    }

    private async Task<List<AiChatMessage>> MessagesAsync(Guid threadId)
    {
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        return await db.AiChatMessages.AsNoTracking()
            .Where(m => m.ThreadId == threadId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();
    }

    private async Task<List<AiUsageLog>> LedgerAsync()
    {
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        return await db.AiUsageLogs.AsNoTracking().ToListAsync();
    }
}
