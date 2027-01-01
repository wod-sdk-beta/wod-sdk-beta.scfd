using System.Globalization;
using System.Text;
using System.Text.Json;
using Scfd.Api.Configurations;
using Scfd.Api.Media.Models;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Api.Media;

/// <summary>Answers <c>assets report</c>: counts of each source's image copies and linked posts.</summary>
/// <remarks>Described in <c>engineering/deployment/deployment.md</c> § Private source media.</remarks>
public static class AssetsVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "assets";

    private const string Usage = """
        Usage: assets report [--sources <id,id>]
        """;

    private const int ResultLineLimit = 16 * 1024;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Runs the verb against the built internal host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb name.</param>
    /// <param name="output">Standard output for one JSON line.</param>
    /// <param name="error">Standard error for usage or a sanitized diagnostic.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>Zero on success, one for a store this image may not read, and two for invalid arguments.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (arguments is not ["report", ..] || !VerbArguments.TryOptions(arguments.Skip(1).ToArray(), out var options))
            return await UsageAsync(error);
        if (options.Keys.FirstOrDefault(name => name != "sources") is { } unknown)
            return await InvalidAsync(error, "--" + unknown);
        if (!VerbArguments.TryIds(options, "sources", out var only))
            return await InvalidAsync(error, "--sources");

        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        var report = await ReadAsync(services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey),
            services.GetRequiredService<IUtcClock>(), only, ct);
        string line = JsonSerializer.Serialize(report, Json);
        int bytes = Encoding.UTF8.GetByteCount(line);
        if (bytes > ResultLineLimit)
            await error.WriteLineAsync($"The result line is {bytes} bytes; Wheelhouse keeps a last line whole only up to {ResultLineLimit / 1024} KiB. Name fewer sources with --sources.");
        await output.WriteLineAsync(line);

        return 0;
    }

    private static async Task<Report> ReadAsync(
        NpgsqlDataSource dataSource,
        IUtcClock clock,
        IReadOnlyList<Guid> only,
        CancellationToken ct)
    {
        var read = await PostgresAssetsReportRepository.ReadAsync(dataSource, clock, only, ct);
        var sources = read.Sources.Select(source => new ContentSourceReport(source.ContentSourceId, source.Key, source.Type, ImagesOf(source.Assets),
            Sizes(source.Assets), new Favicon(source.Assets.IsFaviconCopied), Counts(source.Assets))).ToArray();

        return new Report(read.ReadAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture), sources,
            new Totals(sources.Length, ImagesOf(read.All), Sizes(read.All), Counts(read.All)));
    }

    private static async Task<int> UsageAsync(TextWriter error)
    {
        await error.WriteLineAsync(Usage);

        return 2;
    }

    private static async Task<int> InvalidAsync(TextWriter error, string argument)
    {
        await error.WriteLineAsync($"assets report: {argument} is not valid.");

        return 2;
    }

    private static Images ImagesOf(AssetsModel assets)
    {
        return new(assets.Jobs, assets.Copied, assets.Due, assets.Deferred, assets.ByOutcome);
    }

    private static Bytes Sizes(AssetsModel assets)
    {
        return new(assets.Sized, assets.Unsized, assets.Total, assets.Min, assets.Median, assets.Max);
    }

    private static Posts Counts(AssetsModel assets)
    {
        return new(assets.Posts, assets.PostsWithContact, assets.PostsWithPhone, assets.PostsWithEmail);
    }

    private sealed record Report(
        string GeneratedAt,
        IReadOnlyList<ContentSourceReport> ContentSources,
        Totals Totals);

    private sealed record ContentSourceReport(
        Guid ContentSourceId,
        string Key,
        string Type,
        Images Images,
        Bytes Bytes,
        Favicon Favicon,
        Posts Posts);

    private sealed record Totals(
        int ContentSources,
        Images Images,
        Bytes Bytes,
        Posts Posts);

    private sealed record Images(
        long Jobs,
        long Copied,
        long Due,
        long Deferred,
        SortedDictionary<string, long> ByOutcome);

    private sealed record Bytes(
        long Sized,
        long Unsized,
        long? Total,
        long? Min,
        long? Median,
        long? Max);

    private sealed record Favicon(bool? IsCopied);

    private sealed record Posts(
        long Total,
        long WithContact,
        long WithPhone,
        long WithEmail);
}
