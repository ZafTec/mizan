using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Media;
using Mizan.Infrastructure.Storage;
using Xunit;

namespace Mizan.Tests.Infrastructure;

public class ImageFormatTests
{
    [Theory]
    [InlineData("image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 })]
    [InlineData("image/png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })]
    public void Detect_RecognisesSignatures(string expected, byte[] header)
    {
        ImageFormat.Detect(header).Should().Be(expected);
    }

    [Fact]
    public void Detect_RecognisesGifAndWebp()
    {
        ImageFormat.Detect(Encoding.ASCII.GetBytes("GIF89a...")).Should().Be("image/gif");

        var webp = new List<byte>();
        webp.AddRange(Encoding.ASCII.GetBytes("RIFF"));
        webp.AddRange(new byte[] { 1, 2, 3, 4 });
        webp.AddRange(Encoding.ASCII.GetBytes("WEBP"));
        ImageFormat.Detect(webp.ToArray()).Should().Be("image/webp");
    }

    /// <summary>
    /// The point of sniffing: a file the browser labels image/png is still
    /// rejected when its bytes say otherwise.
    /// </summary>
    [Fact]
    public void Detect_RejectsThingsThatAreNotImages()
    {
        ImageFormat.Detect(Encoding.ASCII.GetBytes("<?php exec($_GET")).Should().BeNull();
        ImageFormat.Detect(Encoding.ASCII.GetBytes("RIFF____AVI ")).Should().BeNull();
        ImageFormat.Detect(ReadOnlySpan<byte>.Empty).Should().BeNull();
        ImageFormat.Detect(new byte[] { 0xFF, 0xD8 }).Should().BeNull();
    }
}

public class StorageKeyTests
{
    private static readonly DateTime March = new(2026, 3, 9, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Build_PutsTheFolderAndDateInFront()
    {
        StorageKey.Build(StorageFolder.Avatars, "me.png", March)
            .Should().MatchRegex(@"^avatars/2026/03/[0-9a-f]{32}\.png$");
    }

    /// <summary>
    /// A file name is caller input. It contributes an extension from a fixed
    /// list and nothing else - no directory, no traversal, no original name.
    /// </summary>
    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("shell.php")]
    [InlineData("no-extension")]
    [InlineData("trick.png.exe")]
    public void Build_NeverLetsAFileNameSteerTheKey(string fileName)
    {
        var key = StorageKey.Build(StorageFolder.Recipes, fileName, March);

        key.Should().StartWith("recipes/2026/03/");
        key.Should().NotContain("..");
        key.Split('/').Should().HaveCount(4);
        Path.GetExtension(key).Should().Be(".bin");
    }

    [Fact]
    public void Build_KeepsAKnownImageExtension()
    {
        Path.GetExtension(StorageKey.Build(StorageFolder.Recipes, "a.JPEG", March)).Should().Be(".jpeg");
        Path.GetExtension(StorageKey.Build(StorageFolder.Recipes, "a.webp", March)).Should().Be(".webp");
    }

    [Theory]
    [InlineData("avatars/2026/03/abc.png", true)]
    [InlineData("recipes/2026/03/abc.png", true)]
    [InlineData("etc/passwd", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsOurs_OnlyAcceptsKnownFolders(string? key, bool expected)
    {
        StorageKey.IsOurs(key).Should().Be(expected);
    }
}

public class StorageUrlTests
{
    private static S3StorageService Create(string? publicBase = "https://media.example.test/assets/mizan", bool forcePathStyle = true)
        => new(new FixedRuntimeOptions<StorageOptions>(new StorageOptions
        {
            ServiceUrl = "https://s3.example.test/storage",
            PublicBaseUrl = publicBase,
            Bucket = "mizan",
            AccessKeyId = "test-access-key",
            SecretAccessKey = "test-secret-key",
            Region = "us-east-1",
            ForcePathStyle = forcePathStyle,
        }), NullLogger<S3StorageService>.Instance);

    [Theory]
    [InlineData("https://media.example.test")]
    [InlineData("https://media.example.test/mizan/")]
    [InlineData("https://media.example.test/public/images/current")]
    public async Task TryGetKey_RoundTripsTheCompletePublicBasePath(string publicBase)
    {
        var storage = Create(publicBase);
        const string key = "avatars/2026/09/avatar.png";

        (await storage.TryGetKeyAsync(await storage.GetUrlAsync(key), CancellationToken.None)).Should().Be(key);
    }

    [Theory]
    [InlineData("https://media.example.test/assets/mizan/recipes/2026/09/photo.png")]
    [InlineData("https://MEDIA.example.test:443/assets/mizan/recipes/2026/09/photo.png")]
    [InlineData("https://s3.example.test/storage/mizan/recipes/2026/09/photo.png?X-Amz-Signature=test&X-Amz-Expires=3600")]
    public async Task TryGetKey_AcceptsPublicAndSignedServiceUrls(string url)
    {
        var storage = Create();

        (await storage.TryGetKeyAsync(url, CancellationToken.None)).Should().Be("recipes/2026/09/photo.png");
    }

    [Theory]
    [InlineData("https://foreign.example.test/assets/mizan/avatars/photo.png")]
    [InlineData("https://media.example.test.foreign.example/assets/mizan/avatars/photo.png")]
    [InlineData("http://media.example.test/assets/mizan/avatars/photo.png")]
    [InlineData("https://media.example.test:8443/assets/mizan/avatars/photo.png")]
    [InlineData("https://user@media.example.test/assets/mizan/avatars/photo.png")]
    [InlineData("https://media.example.test/assets/mizan-other/avatars/photo.png")]
    [InlineData("https://media.example.test/avatars/photo.png")]
    [InlineData("https://s3.example.test/storage/another-bucket/avatars/photo.png")]
    [InlineData("https://s3.example.test/storage/mizan-other/avatars/photo.png")]
    [InlineData("https://s3.example.test/storage/avatars/photo.png")]
    [InlineData("https://s3.example.test/mizan/avatars/photo.png")]
    [InlineData("https://media.example.test/assets/mizan/legacy-media/shared.png")]
    [InlineData("https://media.example.test/assets/mizan/avatars/%2e%2e%2fprivate.png")]
    [InlineData("https://media.example.test/assets/mizan/avatars/photo%5cname.png")]
    [InlineData("https://media.example.test/assets/mizan/avatars/photo%00.png")]
    [InlineData("avatars/photo.png")]
    [InlineData(null)]
    public async Task TryGetKey_RejectsForeignOriginsAndObjectsOutsideConfiguredBoundaries(string? url)
    {
        var storage = Create();

        (await storage.TryGetKeyAsync(url, CancellationToken.None)).Should().BeNull();
    }

    [Theory]
    [InlineData("https://mizan.s3.example.test/storage/meals/2026/09/photo.png?X-Amz-Signature=test", "meals/2026/09/photo.png")]
    [InlineData("https://another.s3.example.test/storage/meals/2026/09/photo.png", null)]
    [InlineData("https://s3.example.test/storage/mizan/meals/2026/09/photo.png", null)]
    public async Task TryGetKey_UsesTheBucketHostForVirtualHostedServiceUrls(string url, string? expected)
    {
        var storage = Create(publicBase: null, forcePathStyle: false);

        (await storage.TryGetKeyAsync(url, CancellationToken.None)).Should().Be(expected);
    }
}

/// <summary>Reading an object back, over the wire: the S3 client against a small server that answers like a bucket.</summary>
public class StorageReadTests
{
    [Fact]
    public async Task Read_ReturnsTheBytes_AndNullForAKeyThatIsGone()
    {
        byte[] photo = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
        using var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        var address = $"http://localhost:{((System.Net.IPEndPoint)probe.LocalEndpoint).Port}/";
        probe.Stop();
        using var bucket = new System.Net.HttpListener { Prefixes = { address } };
        bucket.Start();
        var serving = Task.Run(async () =>
        {
            for (var i = 0; i < 2; i++)
            {
                var call = await bucket.GetContextAsync();
                var found = call.Request.HttpMethod == "GET" && call.Request.Url!.AbsolutePath == "/mizan/meals/2026/12/plate.jpg";
                call.Response.StatusCode = found ? 200 : 404;
                call.Response.ContentType = found ? "image/jpeg" : "application/xml";
                await call.Response.OutputStream.WriteAsync(found ? photo : Encoding.UTF8.GetBytes("<Error><Code>NoSuchKey</Code></Error>"));
                call.Response.Close();
            }
        });
        var storage = new S3StorageService(new FixedRuntimeOptions<StorageOptions>(new StorageOptions
        {
            ServiceUrl = address,
            Bucket = "mizan",
            AccessKeyId = "test-access-key",
            SecretAccessKey = "test-secret-key",
            Region = "us-east-1",
            ForcePathStyle = true,
        }), NullLogger<S3StorageService>.Instance);

        (await storage.ReadAsync("meals/2026/12/plate.jpg")).Should().Equal(photo);
        (await storage.ReadAsync("meals/2026/12/gone.jpg")).Should().BeNull();
        await serving;
    }
}

public class ModelFormatTests
{
    [Fact]
    public void AGlb2Header_IsRecognised()
    {
        ModelFormat.Detect(new byte[] { 0x67, 0x6C, 0x54, 0x46, 2, 0, 0, 0, 12, 0, 0, 0 }).Should().Be("model/gltf-binary");
    }

    [Fact]
    public void AnythingElse_IsNot()
    {
        ModelFormat.Detect(new byte[] { 0x67, 0x6C, 0x54, 0x46, 1, 0, 0, 0 }).Should().BeNull("glTF 1 is a different format");
        ModelFormat.Detect(Encoding.ASCII.GetBytes("<html>glTF</html>")).Should().BeNull();
        ModelFormat.Detect(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }).Should().BeNull();
        ModelFormat.Detect(ReadOnlySpan<byte>.Empty).Should().BeNull();
    }

    [Fact]
    public void ModelsAndExerciseMedia_HaveFoldersOfTheirOwn_AndGlbKeepsItsExtension()
    {
        var now = new DateTime(2026, 3, 9, 12, 0, 0, DateTimeKind.Utc);
        StorageKey.Build(StorageFolder.Models, "squat.glb", now).Should().MatchRegex(@"^models/2026/03/[0-9a-f]{32}\.glb$");
        StorageKey.Build(StorageFolder.Exercises, "squat.png", now).Should().StartWith("exercises/");
        StorageKey.IsOurs("models/2026/03/abc.glb").Should().BeTrue();
    }
}
