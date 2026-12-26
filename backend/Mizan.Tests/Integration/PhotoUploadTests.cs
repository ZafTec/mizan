using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Infrastructure.Data;
using Xunit;

namespace Mizan.Tests.Integration;

/// <summary>
/// A connected app sends a photo's file to a one-time address and names it by photoId afterwards (docs/MCP.md#images, #113).
/// The address takes one photo from whoever holds it; the photo then belongs to the person who asked and to nobody else.
/// </summary>
[Collection("ApiIntegration")]
public sealed class PhotoUploadTests : IAsyncLifetime
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x42, 0x43];

    private const string Analysis = """
        {"foods":[{"name":"Grilled chicken breast","portionGrams":150,"calories":248,"protein":46.5,"carbs":0,"fat":5.4}],
         "totalCalories":248,"confidence":0.72,"note":"Portion estimated from the plate."}
        """;

    private readonly ApiTestFixture _fixture;
    private readonly PhotoStore _store = new();
    private readonly WebApplicationFactory<Program> _api;

    public PhotoUploadTests(ApiTestFixture fixture)
    {
        _fixture = fixture;
        _api = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IStorageService>();
            services.AddSingleton<IStorageService>(_store);
        }));
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task AnAppSendsTheFile_ThenEstimatesByItsPhotoId_AndThePhotoIsStoredOnce()
    {
        var (person, _) = await PersonAsync();
        var slot = await StartAsync(person);
        slot.Url.Should().StartWith("http://localhost:3000/api/Uploads/photo/");
        slot.Data.GetProperty("maxBytes").GetInt32().Should().Be(8 * 1024 * 1024);
        slot.Data.GetProperty("expiresAt").GetDateTime().Should().BeCloseTo(DateTime.UtcNow.AddMinutes(10), TimeSpan.FromMinutes(1));
        slot.Data.GetProperty("next").GetString().Should().Contain("kind \"photo\"").And.Contain("PUT");

        // The app has no session here: the address is the whole permission.
        var sent = await SendAsync(slot.Url, Jpeg);
        sent.StatusCode.Should().Be(HttpStatusCode.OK, await sent.Content.ReadAsStringAsync());
        (await sent.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("photoId").GetGuid().Should().Be(slot.PhotoId);

        _fixture.Ai.Reply(Analysis);
        var estimate = await ToolAsync(person, "estimate_food", new { kind = "photo", photoId = slot.PhotoId });
        estimate.GetProperty("isError").GetBoolean().Should().BeFalse(estimate.ToString());
        var data = estimate.GetProperty("data");
        data.GetProperty("foods")[0].GetProperty("name").GetString().Should().ContainEquivalentOf("chicken breast");
        data.GetProperty("imageUrl").GetString().Should().StartWith("https://files.test/meals/");
        _store.Files.Should().ContainSingle("the photo that arrived is the one kept");

        // It is on the same 30-day clock as any analysed photo, and its owner can delete it sooner.
        using (var scope = _fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
            (await db.OutboxJobs.CountAsync(j => j.Type == OutboxJobTypes.AnalysisPhotoExpiry)).Should().Be(1);
        }
        (await person.DeleteAsync($"/api/Nutrition/ai/photo?imageUrl={Uri.EscapeDataString(data.GetProperty("imageUrl").GetString()!)}"))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        Failed(await ToolAsync(person, "estimate_food", new { kind = "photo", photoId = slot.PhotoId })).Should().Contain("not found");
    }

    [Fact]
    public async Task SomeoneElsesPhotoId_ReadsLikeOneThatDoesNotExist()
    {
        var (owner, _) = await PersonAsync();
        var (stranger, _) = await PersonAsync();
        var slot = await StartAsync(owner);
        (await SendAsync(slot.Url, Jpeg)).StatusCode.Should().Be(HttpStatusCode.OK);

        var theirs = Failed(await ToolAsync(stranger, "estimate_food", new { kind = "photo", photoId = slot.PhotoId }));
        var unknown = Failed(await ToolAsync(stranger, "estimate_food", new { kind = "photo", photoId = Guid.NewGuid() }));
        var image = Failed(await ToolAsync(stranger, "save_food", new { kind = "image", photoId = slot.PhotoId }));

        theirs.Should().Be(unknown).And.Be(image);
        _fixture.Ai.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task AnAddressTakesOnePhoto_AndAWrongOrExpiredOneTakesNone()
    {
        var (person, _) = await PersonAsync();
        var used = await StartAsync(person);
        (await SendAsync(used.Url, Jpeg)).StatusCode.Should().Be(HttpStatusCode.OK);
        var again = await SendAsync(used.Url, Jpeg);
        var wrong = await SendAsync("http://localhost:3000/api/Uploads/photo/not-an-address", Jpeg);

        var late = await StartAsync(person);
        using (var scope = _fixture.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<MizanDbContext>().PhotoUploads.Where(p => p.Id == late.PhotoId)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.ExpiresAt, DateTime.UtcNow.AddSeconds(-1)));
        }
        var expired = await SendAsync(late.Url, Jpeg);

        foreach (var refused in new[] { again, wrong, expired })
        {
            refused.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await refused.Content.ReadAsStringAsync()).Should().Be(await wrong.Content.ReadAsStringAsync(), "which of the three it was is nobody's to learn");
        }
        _store.Files.Should().ContainSingle();
    }

    [Fact]
    public async Task TwoPhotosAtOnce_KeepOne()
    {
        var (person, _) = await PersonAsync();
        var slot = await StartAsync(person);

        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => SendAsync(slot.Url, Jpeg)));

        answers.Count(a => a.StatusCode == HttpStatusCode.OK).Should().Be(1);
        answers.Count(a => a.StatusCode == HttpStatusCode.NotFound).Should().Be(5);
        _store.Files.Should().ContainSingle();
    }

    [Fact]
    public async Task AFileThatIsNotAnImage_OrIsTooLarge_IsRefused_AndTheAddressStaysOpenForTheRightOne()
    {
        var (person, _) = await PersonAsync();
        var slot = await StartAsync(person);

        await RefusedAsync(await SendAsync(slot.Url, "%PDF-1.7 a menu"u8.ToArray()), "not a JPEG");
        await RefusedAsync(await SendAsync(slot.Url, []), "No photo was sent");
        await RefusedAsync(await SendAsync(slot.Url, [.. Jpeg, .. new byte[8 * 1024 * 1024]]), "8 MB at most");
        await RefusedAsync(await SendAsync(slot.Url, [.. Jpeg, .. new byte[8 * 1024 * 1024]], declareLength: false), "8 MB at most");
        _store.Files.Should().BeEmpty();
        Failed(await ToolAsync(person, "estimate_food", new { kind = "photo", photoId = slot.PhotoId })).Should().Contain("No photo has arrived");

        (await SendAsync(slot.Url, Jpeg)).StatusCode.Should().Be(HttpStatusCode.OK);

        static async Task RefusedAsync(HttpResponseMessage response, string message)
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain(message);
        }
    }

    [Fact]
    public async Task WhenStorageFails_TheAddressStaysOpen()
    {
        var (person, _) = await PersonAsync();
        var slot = await StartAsync(person);

        _store.Down = true;
        (await SendAsync(slot.Url, Jpeg)).IsSuccessStatusCode.Should().BeFalse();
        _store.Down = false;
        (await SendAsync(slot.Url, Jpeg)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AnUploadedImage_BecomesARecipePhoto_AndTheOtherWaysStillWork()
    {
        var (person, _) = await PersonAsync();
        var slot = await StartAsync(person, "save_food", "image_upload");
        slot.Data.GetProperty("next").GetString().Should().Contain("save_food").And.Contain("kind \"image\"");
        (await SendAsync(slot.Url, Jpeg)).StatusCode.Should().Be(HttpStatusCode.OK);

        var stored = await ToolAsync(person, "save_food", new { kind = "image", photoId = slot.PhotoId });
        stored.GetProperty("isError").GetBoolean().Should().BeFalse(stored.ToString());
        stored.GetProperty("data").GetProperty("url").GetString().Should().StartWith("https://files.test/recipes/", "a recipe's photo does not go after 30 days");

        // Base64 and an address, as before; two at once is a mistake to name, not to guess at.
        _fixture.Ai.Reply(Analysis);
        (await ToolAsync(person, "estimate_food", new { kind = "photo", imageBase64 = Convert.ToBase64String(Jpeg) }))
            .GetProperty("isError").GetBoolean().Should().BeFalse();
        var url = $"https://images.example.com/plate-{Guid.NewGuid():N}.jpg";
        _fixture.RemoteImages.Serve(url, Jpeg);
        _fixture.Ai.Reply(Analysis);
        (await ToolAsync(person, "estimate_food", new { kind = "photo", imageUrl = url })).GetProperty("isError").GetBoolean().Should().BeFalse();
        Failed(await ToolAsync(person, "estimate_food", new { kind = "photo", photoId = slot.PhotoId, imageUrl = url })).Should().Contain("one way only");
        Failed(await ToolAsync(person, "save_food", new { kind = "image", photoId = slot.PhotoId, imageUrl = url })).Should().Contain("one way only");
    }

    [Fact]
    public async Task APersonMayHaveTenAddressesWaiting_AndExpiredOnesMakeRoom()
    {
        var (person, userId) = await PersonAsync();
        for (var i = 0; i < PhotoUpload.MaxWaiting; i++) await StartAsync(person);

        Failed(await ToolAsync(person, "estimate_food", new { kind = "upload" })).Should().Contain("still waiting");

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        await db.PhotoUploads.ExecuteUpdateAsync(set => set.SetProperty(p => p.ExpiresAt, DateTime.UtcNow.AddSeconds(-1)));
        await StartAsync(person);
        (await db.PhotoUploads.CountAsync(p => p.UserId == userId)).Should().Be(1, "the leftovers go when the next one is asked for");
    }

    [Fact]
    public async Task OnlyAHashOfTheAddressIsKept_AndAViewOnAnyOriginMaySendToIt_WithoutACookie()
    {
        var (person, _) = await PersonAsync();
        var slot = await StartAsync(person);
        var token = slot.Url[(slot.Url.LastIndexOf('/') + 1)..];
        using (var scope = _fixture.Services.CreateScope())
        {
            var row = await scope.ServiceProvider.GetRequiredService<MizanDbContext>().PhotoUploads.SingleAsync();
            row.TokenHash.Should().NotContain(token).And.HaveLength(64);
        }

        using var app = _api.CreateClient();
        var preflight = new HttpRequestMessage(HttpMethod.Options, new Uri(slot.Url).AbsolutePath);
        preflight.Headers.Add("Origin", "null");
        preflight.Headers.Add("Access-Control-Request-Method", "PUT");
        preflight.Headers.Add("Access-Control-Request-Headers", "content-type");
        var allowed = await app.SendAsync(preflight);
        allowed.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal("*");
        allowed.Headers.GetValues("Access-Control-Allow-Methods").Should().ContainSingle().Which.Should().Contain("PUT");
        allowed.Headers.Contains("Access-Control-Allow-Credentials").Should().BeFalse();

        // A refusal is readable to the view too, so it can say why.
        (await SendAsync(slot.Url, [1, 2, 3], origin: "null")).Headers.GetValues("Access-Control-Allow-Origin").Should().Equal("*");
        (await SendAsync(slot.Url, Jpeg, origin: "null")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SomeoneNotSignedIn_CannotAskForAnAddress()
    {
        using var nobody = _api.CreateClient();
        (await nobody.PostAsJsonAsync("/api/tools/estimate_food/call", new { surface = "mcp", arguments = new { kind = "upload" } }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private sealed record Slot(Guid PhotoId, string Url, JsonElement Data);

    private static async Task<Slot> StartAsync(HttpClient person, string tool = "estimate_food", string kind = "upload")
    {
        var result = await ToolAsync(person, tool, new { kind });
        result.GetProperty("isError").GetBoolean().Should().BeFalse(result.ToString());
        var data = result.GetProperty("data");
        return new Slot(data.GetProperty("photoId").GetGuid(), data.GetProperty("uploadUrl").GetString()!, data);
    }

    private async Task<HttpResponseMessage> SendAsync(string url, byte[] bytes, bool declareLength = true, string? origin = null)
    {
        using var app = _api.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Put, new Uri(url).AbsolutePath)
        {
            Content = declareLength ? new ByteArrayContent(bytes) : new StreamContent(new Unmeasured(bytes)),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        if (origin is not null) request.Headers.Add("Origin", origin);
        return await app.SendAsync(request);
    }

    private static async Task<JsonElement> ToolAsync(HttpClient person, string tool, object arguments)
    {
        var response = await person.PostAsJsonAsync($"/api/tools/{tool}/call", new { surface = "mcp", arguments });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string Failed(JsonElement result)
    {
        result.GetProperty("isError").GetBoolean().Should().BeTrue(result.ToString());
        return result.GetProperty("text").GetString()!;
    }

    private async Task<(HttpClient Client, Guid UserId)> PersonAsync()
    {
        _fixture.Ai.Reset();
        var id = Guid.NewGuid();
        var email = $"upload-{id:N}@example.com";
        await _fixture.SeedUserAsync(id, email);
        await _fixture.GrantProAsync(id);
        var client = _api.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", _fixture.CreateAuthenticatedClient(id, email).DefaultRequestHeaders.GetValues("Cookie"));
        return (client, id);
    }

    /// <summary>A body whose length the sender does not say.</summary>
    private sealed class Unmeasured(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    private sealed class PhotoStore : IStorageService
    {
        private const string Base = "https://files.test/";

        public System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Files { get; } = new();

        public bool Down { get; set; }

        public async Task<StoredObject> UploadAsync(StorageUpload upload, CancellationToken cancellationToken = default)
        {
            if (Down) throw new InvalidOperationException("The store is down.");
            using var buffer = new MemoryStream();
            await upload.Content.CopyToAsync(buffer, cancellationToken);
            var key = $"{upload.Folder.ToString().ToLowerInvariant()}/{Guid.NewGuid():N}.jpg";
            Files[key] = buffer.ToArray();
            return new StoredObject(key, Base + key);
        }

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            Files.TryRemove(key, out _);
            return Task.CompletedTask;
        }

        public Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Files.TryGetValue(key, out var bytes) ? bytes : null);

        public Task<string> GetUrlAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(Base + key);

        public Task<string?> TryGetKeyAsync(string? url, CancellationToken cancellationToken = default) =>
            Task.FromResult(url is not null && url.StartsWith(Base, StringComparison.Ordinal) ? url[Base.Length..] : null);
    }
}
