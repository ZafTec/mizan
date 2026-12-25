extern alias telegram;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Mizan.Application.Telegram;
using Mizan.Contracts.Telegram;
using Mizan.Domain.Entities;
using telegram::Mizan.Telegram;
using telegram::Mizan.Telegram.Backend;
using telegram::Mizan.Telegram.Bot;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>#201: a webhook update is kept before the bot answers Telegram, and handled once even when the first try fails.</summary>
[Collection("ApiIntegration")]
public sealed class TelegramUpdateInboxStoryTests
{
    private const long Chat = 3001;
    private readonly ApiTestFixture _fixture;
    private readonly PlanningWorld _world;

    public TelegramUpdateInboxStoryTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _world = new PlanningWorld(fixture);
    }

    [Fact]
    public async Task AnUpdateThatFailsOnce_IsHandledOnTheRetry_AndWritesOnce()
    {
        var world = await LinkedAsync();
        await StoreAsync(world.Api, 11, Text("/weight 82.4"));
        world.Backend.LoseAnswersTo["82.4"] = 1;

        await world.RunAsync();
        world.Telegram.Texts.Should().BeEmpty("the first try fails after the weight was saved, and only the last one apologises");
        await LetWaitingUpdatesRunAsync();
        await world.RunAsync();

        world.Telegram.Texts.Should().ContainSingle().Which.Should().Be("Logged 82.4 kg.");
        world.Backend.Replayed.Should().Contain("/api/BodyMeasurements", "the retry sent the same write with the same key");
        var measured = await _world.DbAsync(db => db.BodyMeasurements.AsNoTracking().SingleAsync(m => m.UserId == world.User));
        measured.WeightKg.Should().Be(82.4m);
        await ShouldBeFinishedAsync(11);
    }

    [Fact]
    public async Task AnUpdateThatKeepsFailing_IsToldToThePersonOnce_AndLetsTheNextMessageThrough()
    {
        var world = await LinkedAsync();
        await StoreAsync(world.Api, 21, Text("/weight 82.4"));
        await StoreAsync(world.Api, 22, Text("/weight 81"));
        world.Backend.LoseAnswersTo["82.4"] = int.MaxValue;

        for (var attempt = 0; attempt < TelegramUpdate.MaxAttempts; attempt++)
        {
            await world.RunAsync();
            await LetWaitingUpdatesRunAsync();
        }
        await world.RunAsync();

        world.Telegram.Texts.Should().Equal("Something went wrong on my side. Try again in a moment.", "Logged 81 kg.");
        await ShouldBeFinishedAsync(21);
        await ShouldBeFinishedAsync(22);
    }

    [Fact]
    public async Task TheSameUpdateTwice_GivesOneAnswer()
    {
        var world = await LinkedAsync();
        await Task.WhenAll(StoreAsync(world.Api, 31, Text("/weight 80")), StoreAsync(world.Api, 31, Text("/weight 80")));
        await world.RunAsync();
        await StoreAsync(world.Api, 31, Text("/weight 80"));
        await world.RunAsync();

        world.Telegram.Texts.Should().Equal("Logged 80 kg.");
    }

    [Fact]
    public async Task OneChatIsAnsweredInOrder_WhileAnotherDoesNotWait_AndARestartPicksUpWhatWasHeld()
    {
        var world = await LinkedAsync();
        await StoreAsync(world.Api, 42, Text("second"));
        await StoreAsync(world.Api, 41, Text("first"));
        await StoreAsync(world.Api, 43, Text("elsewhere", chat: 9), chat: 9);

        (await world.Api.ClaimUpdateAsync(default))!.UpdateId.Should().Be(41);
        (await world.Api.ClaimUpdateAsync(default))!.UpdateId.Should().Be(43);
        (await world.Api.ClaimUpdateAsync(default)).Should().BeNull("the second message waits for the first");

        await world.Api.ReleaseUpdatesAsync(default);
        var again = await world.Api.ClaimUpdateAsync(default);
        again.Should().BeEquivalentTo(new { UpdateId = 41L, LastAttempt = false, GaveUp = false }, o => o.ExcludingMissingMembers());
        await world.Api.FinishUpdateAsync(41, succeeded: true, default);
        (await world.Api.ClaimUpdateAsync(default))!.UpdateId.Should().Be(42);
    }

    [Fact]
    public async Task OnlyTheBotReachesTheUpdates()
    {
        var (_, client) = await _world.PersonAsync("curious");
        (await client.PostAsync("/api/Telegram/updates/claim", null)).StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    // ---- the world --------------------------------------------------------

    private async Task<BotWorld> LinkedAsync()
    {
        await _fixture.ResetDatabaseAsync();
        var (id, web) = await _world.PersonAsync("chatter");
        await _fixture.GrantProAsync(id);
        var world = new BotWorld(_fixture, id);
        var code = (await (await web.PostAsync("/api/Telegram/link", null)).Content.ReadFromJsonAsync<TelegramLinkCodeDto>())!.Code;
        (await world.Api.LinkAsync(code, Chat, "t", default)).Linked.Should().BeTrue();
        return world;
    }

    private static async Task StoreAsync(MizanApiClient api, long id, Update update, long chat = Chat) =>
        (await api.StoreUpdateAsync(new StoreTelegramUpdateRequest(id, chat, JsonSerializer.Serialize(update with { UpdateId = id })), default))
            .Should().BeTrue();

    private static Update Text(string text, long chat = Chat) => new()
    {
        Message = new Message
        {
            MessageId = 10,
            From = new TelegramUser { Id = chat, FirstName = "T" },
            Chat = new Chat { Id = chat, Type = "private" },
            Text = text,
        },
    };

    /// <summary>Ends the wait before a retry.</summary>
    private Task LetWaitingUpdatesRunAsync() => _world.DbAsync(db =>
        db.TelegramUpdates.ExecuteUpdateAsync(u => u.SetProperty(x => x.HeldUntil, (DateTime?)null)));

    private async Task ShouldBeFinishedAsync(long id)
    {
        var row = await _world.DbAsync(db => db.TelegramUpdates.AsNoTracking().SingleAsync(u => u.UpdateId == id));
        row.CompletedAt.Should().NotBeNull();
        row.Payload.Should().BeNull("a person's message is not kept once it is answered");
    }

    /// <summary>The bot's queue against the real API, with Telegram played from here.</summary>
    private sealed class BotWorld
    {
        private readonly UpdateQueueWorker _worker;

        public BotWorld(ApiTestFixture fixture, Guid user)
        {
            User = user;
            Backend = new Recorder(fixture.Server.CreateHandler());
            var options = Options.Create(new TelegramBotOptions
            {
                BotToken = "123:test",
                ServiceApiKey = "test-api-key",
                ApiUrl = "http://localhost",
                PublicUrl = "https://mizan.test",
            });
            var services = new ServiceCollection()
                .AddSingleton(options)
                .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
                .AddTransient(_ => new TelegramClient(new HttpClient(Telegram, disposeHandler: false), options, NullLogger<TelegramClient>.Instance))
                .AddTransient(_ => new MizanApiClient(new HttpClient(Backend, disposeHandler: false), options, NullLogger<MizanApiClient>.Instance))
                .AddScoped<UpdateHandler>()
                .BuildServiceProvider();
            Api = services.GetRequiredService<MizanApiClient>();
            _worker = new UpdateQueueWorker(
                services.GetRequiredService<IServiceScopeFactory>(), new UpdateSignal(),
                new BotSettings(Options.Create(new TelegramBotEnvironment())), NullLogger<UpdateQueueWorker>.Instance);
        }

        public Guid User { get; }
        public MizanApiClient Api { get; }
        public FakeTelegram Telegram { get; } = new();
        public Recorder Backend { get; }

        /// <summary>Handles everything that can run now, and what that lets through.</summary>
        public async Task RunAsync()
        {
            for (var pass = 0; pass < 3; pass++)
            {
                await _worker.TakeAllAsync(default);
                await _worker.IdleAsync();
            }
        }
    }

    /// <summary>Passes calls to the API, notes the ones it answered from an earlier one, and can lose an answer on the way back.</summary>
    private sealed class Recorder(HttpMessageHandler api) : DelegatingHandler(api)
    {
        public List<string> Replayed { get; } = [];

        /// <summary>How many answers are still lost for a write whose body holds the text.</summary>
        public Dictionary<string, int> LoseAnswersTo { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.Contains("Idempotent-Replayed")) lock (Replayed) Replayed.Add(request.RequestUri!.AbsolutePath);
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            if (request.RequestUri!.AbsolutePath == "/api/BodyMeasurements")
                foreach (var (text, left) in LoseAnswersTo.ToList())
                    if (left > 0 && body.Contains(text))
                    {
                        LoseAnswersTo[text] = left - 1;
                        throw new HttpRequestException("Connection reset by peer");
                    }
            return response;
        }
    }

    private sealed class FakeTelegram : HttpMessageHandler
    {
        public List<string> Texts { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/sendMessage", StringComparison.Ordinal))
            {
                var text = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement.GetProperty("text").GetString()!;
                lock (Texts) Texts.Add(text);
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"ok":true,"result":{}}""", Encoding.UTF8, "application/json"),
            };
        }
    }
}
