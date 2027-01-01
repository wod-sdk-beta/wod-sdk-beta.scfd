using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Web.Compression;
using WoD.Sdk.Beta.Be.Web.Hosting;

namespace Be.Data.Tests.Unit;

/// <summary>Pins how a file with compressed copies is answered, under Core's SPA hosting and compression.</summary>
public sealed class PrecompressedStaticFileTests : IAsyncLifetime
{
    private const string Asset = "/assets/app-Bx3kQ9.js";
    private const string Lone = "/assets/lone-Cy4lR0.js";
    private const string Stale = "/assets/stale-Dz5mS1.js";
    private static readonly DateTime Built = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private readonly string _root = Directory.CreateTempSubdirectory("precompressed-").FullName;
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    private string WebRoot => Path.Combine(_root, "wwwroot");

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.Combine(WebRoot, "assets"));
        WriteWithCopies("/index.html", Text("<p>shell</p>"), Built.AddMinutes(1));
        WriteWithCopies(Asset, Text("export const asset = 1;"), Built.AddMinutes(1));
        WriteWithCopies(Stale, Text("export const stale = 1;"), Built.AddMinutes(-1));
        Write(Lone, Text("export const lone = 1;"), Built);
        // Beside the web root, not in it.
        Write("/../secret.js", Text("export const secret = 1;"), Built);
        Write("/../secret.js.br", [1, 2, 3], Built);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { WebRootPath = WebRoot });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddBrotliGzipCompression();
        _app = builder.Build();
        _app.UsePrecompressedStaticFiles();
        _app.UseResponseCompression();
        _app.UseSpaHosting();
        _app.UseRouting();
        _app.MapSpaFallback();
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.First()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData("br", "br")]
    [InlineData("gzip", "gzip")]
    [InlineData("gzip, deflate, br, zstd", "br")]
    [InlineData("BR", "br")]
    [InlineData("br;q=0.5, gzip", "gzip")]
    [InlineData("br;q=0, gzip", "gzip")]
    [InlineData("*", "br")]
    [InlineData("br;q=0, *", "gzip")]
    [InlineData("br, identity;q=0", "br")]
    [InlineData("br;q=0.8, identity;q=0.2", "br")]
    public async Task Get_ShouldAnswerTheCopy_WhenTheCallerTakesItsCoding(string acceptEncoding, string coding)
    {
        using var response = await SendAsync(HttpMethod.Get, Asset, acceptEncoding);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentEncoding.Should().Equal(coding);
        // The copy's own bytes: response compression added no second layer.
        (await response.Content.ReadAsByteArrayAsync()).Should().Equal(Copy(Asset, coding));
        response.Content.Headers.ContentLength.Should().Be(Copy(Asset, coding).Length);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/javascript");
        response.Headers.Vary.Should().Equal("Accept-Encoding");
        response.Headers.CacheControl!.ToString().Should().Contain("immutable");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("identity")]
    [InlineData("deflate")]
    [InlineData("br;q=0, gzip;q=0")]
    [InlineData("br;q=0.5, identity")]
    [InlineData("*;q=0")]
    [InlineData("identity;q=0")]
    public async Task Get_ShouldAnswerTheFileAsItIs_WhenTheCallerTakesNoCopy(string? acceptEncoding)
    {
        using var response = await SendAsync(HttpMethod.Get, Asset, acceptEncoding);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentEncoding.Should().BeEmpty();
        (await response.Content.ReadAsByteArrayAsync()).Should().Equal(Original(Asset));
        response.Headers.Vary.Should().Equal("Accept-Encoding");
        response.Headers.CacheControl!.ToString().Should().Contain("immutable");
    }

    [Fact]
    public async Task Head_ShouldAnswerTheCopysHeaders_WithoutABody()
    {
        using var get = await SendAsync(HttpMethod.Get, Asset, "br");

        using var head = await SendAsync(HttpMethod.Head, Asset, "br");

        head.StatusCode.Should().Be(HttpStatusCode.OK);
        head.Content.Headers.ContentEncoding.Should().Equal("br");
        head.Content.Headers.ContentLength.Should().Be(Copy(Asset, "br").Length);
        head.Headers.ETag.Should().Be(get.Headers.ETag);
        head.Headers.Vary.Should().Equal("Accept-Encoding");
        (await head.Content.ReadAsByteArrayAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Get_ShouldAnswer304_OnlyToTheTagOfTheSameCoding()
    {
        using var plain = await SendAsync(HttpMethod.Get, Asset, null);
        using var brotli = await SendAsync(HttpMethod.Get, Asset, "br");
        using var gzip = await SendAsync(HttpMethod.Get, Asset, "gzip");
        new[] { plain.Headers.ETag, brotli.Headers.ETag, gzip.Headers.ETag }.Should().OnlyHaveUniqueItems().And.NotContainNulls();

        using var same = await SendAsync(HttpMethod.Get, Asset, "br", request => request.Headers.IfNoneMatch.Add(brotli.Headers.ETag!));
        using var other = await SendAsync(HttpMethod.Get, Asset, "br", request => request.Headers.IfNoneMatch.Add(plain.Headers.ETag!));

        same.StatusCode.Should().Be(HttpStatusCode.NotModified);
        same.Headers.Vary.Should().Equal("Accept-Encoding");
        (await same.Content.ReadAsByteArrayAsync()).Should().BeEmpty();
        other.StatusCode.Should().Be(HttpStatusCode.OK);
        other.Content.Headers.ContentEncoding.Should().Equal("br");
    }

    [Fact]
    public async Task Get_ShouldAnswerARangeOfTheCopysBytes()
    {
        using var response = await SendAsync(HttpMethod.Get, Asset, "br", request => request.Headers.Range = new RangeHeaderValue(2, 9));

        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        response.Content.Headers.ContentEncoding.Should().Equal("br");
        response.Content.Headers.ContentRange!.ToString().Should().Be($"bytes 2-9/{Copy(Asset, "br").Length}");
        (await response.Content.ReadAsByteArrayAsync()).Should().Equal(Copy(Asset, "br")[2..10]);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/sources/42")]
    public async Task Get_ShouldAnswerTheShellsCopy_AndStillRevalidateIt(string path)
    {
        using var response = await SendAsync(HttpMethod.Get, path, "br");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentEncoding.Should().Equal("br");
        (await response.Content.ReadAsByteArrayAsync()).Should().Equal(Copy("/index.html", "br"));
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        response.Headers.CacheControl!.NoCache.Should().BeTrue();
        response.Headers.Vary.Should().Equal("Accept-Encoding");
    }

    [Theory]
    [InlineData(Stale)]
    [InlineData(Lone)]
    public async Task Get_ShouldCompressTheFileItself_WhenItHasNoCopyOfItsOwn(string path)
    {
        using var response = await SendAsync(HttpMethod.Get, path, "br");

        response.Content.Headers.ContentEncoding.Should().Equal("br");
        await using var body = new BrotliStream(await response.Content.ReadAsStreamAsync(), CompressionMode.Decompress);
        using var text = new MemoryStream();
        await body.CopyToAsync(text);
        text.ToArray().Should().Equal(Original(path));
    }

    [Fact]
    public async Task Get_ShouldTreatACopyAskedByNameAsAnyFile()
    {
        using var brotli = await SendAsync(HttpMethod.Get, Asset + ".br", "br");
        using var gzip = await SendAsync(HttpMethod.Get, Asset + ".gz", "br, gzip");

        // Static files know no .br type, and serve .gz as a gzip file.
        brotli.StatusCode.Should().Be(HttpStatusCode.NotFound);
        gzip.Content.Headers.ContentEncoding.Should().BeEmpty();
        gzip.Content.Headers.ContentType!.MediaType.Should().Be("application/x-gzip");
        (await gzip.Content.ReadAsByteArrayAsync()).Should().Equal(Copy(Asset, "gzip"));
    }

    [Theory]
    [InlineData("/../secret.js")]
    [InlineData("/assets/../../secret.js")]
    public async Task Lookup_ShouldFindNothing_OutsideTheWebRoot(string path)
    {
        var file = await LookUpAsync(requested: path, asked: path, HttpMethods.Get);

        file.Exists.Should().BeFalse();
    }

    [Theory]
    [InlineData("/other.js", "GET")]
    [InlineData(Asset, "POST")]
    public async Task Lookup_ShouldReadTheFileAsItIs_WhenTheRequestDoesNotAskForIt(string requested, string method)
    {
        var file = await LookUpAsync(requested, asked: Asset, method);

        file.Length.Should().Be(Original(Asset).Length);
    }

    private static byte[] Text(string line)
    {
        return Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat(line + "\n", 200)));
    }

    private async Task<IFileInfo> LookUpAsync(
        string requested,
        string asked,
        string method)
    {
        using var disk = new PhysicalFileProvider(WebRoot);
        var files = new PrecompressedFileProvider(disk);
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = requested;
        context.Request.Headers.AcceptEncoding = "br";
        IFileInfo? file = null;

        await files.InvokeAsync(context, _ =>
        {
            file = files.GetFileInfo(asked);
            return Task.CompletedTask;
        });

        return file!;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string? acceptEncoding,
        Action<HttpRequestMessage>? prepare = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (acceptEncoding is not null)
            request.Headers.TryAddWithoutValidation("Accept-Encoding", acceptEncoding);
        prepare?.Invoke(request);
        return await _client.SendAsync(request);
    }

    private string FileOf(string path)
    {
        return Path.GetFullPath(WebRoot + path);
    }

    private byte[] Original(string path)
    {
        return File.ReadAllBytes(FileOf(path));
    }

    private byte[] Copy(string path, string coding)
    {
        return File.ReadAllBytes(FileOf(path) + (coding == "br" ? ".br" : ".gz"));
    }

    private void Write(
        string path,
        byte[] bytes,
        DateTime writtenAtUtc)
    {
        File.WriteAllBytes(FileOf(path), bytes);
        File.SetLastWriteTimeUtc(FileOf(path), writtenAtUtc);
    }

    private void WriteWithCopies(
        string path,
        byte[] bytes,
        DateTime copiedAtUtc)
    {
        Write(path, bytes, Built);
        Write(path + ".br", Compressed(bytes, static target => new BrotliStream(target, CompressionLevel.SmallestSize, leaveOpen: true)), copiedAtUtc);
        Write(path + ".gz", Compressed(bytes, static target => new GZipStream(target, CompressionLevel.SmallestSize, leaveOpen: true)), copiedAtUtc);
    }

    private static byte[] Compressed(byte[] bytes, Func<Stream, Stream> compressor)
    {
        using var target = new MemoryStream();
        using (var stream = compressor(target))
            stream.Write(bytes);
        return target.ToArray();
    }
}
