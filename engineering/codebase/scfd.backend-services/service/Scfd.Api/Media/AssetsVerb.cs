using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Scfd.Api.Configurations;
using Scfd.Api.Media.Models;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Api.Media;

/// <summary>Answers <c>assets report</c>: reads each source's image copies by state, why the rest did not copy, the bytes of each
/// copy, and how many of its live posts carry a contact, from the deployed host, so a platform job reads the counts with no
/// database access and no operator token.</summary>
/// <remarks>
///   - <c>assets report [--sources &lt;id,id&gt;]</c> writes nothing (one read-only, repeatable-read transaction), prints one JSON line and
///     exits <c>0</c>: <c>generatedAt</c>, <c>sources</c> and <c>totals</c>; <c>--sources</c> limits it to the named sources
///   - a source is listed when it is active and has any asset job or any linked post: <c>postSourceId</c>, <c>handle</c>, <c>family</c>,
///     <c>images</c> (<c>jobs</c>, <c>copied</c>, <c>due</c> not copied and due to retry, <c>deferred</c> not copied and waiting,
///     <c>byOutcome</c> per recorded outcome, <c>unrecorded</c> for an attempt older than <c>020-asset-outcomes</c> or not yet made),
///     <c>bytes</c> of the copied images (<c>sized</c>, <c>unsized</c>, and <c>total</c>, <c>min</c>, <c>median</c>, <c>max</c> over the
///     sized ones, <c>null</c> when none is; the median is the lower middle value of an even count), <c>favicon</c> (<c>copied</c>,
///     <c>null</c> with no job) and <c>posts</c> (<c>total</c>, <c>withContact</c>, <c>withPhone</c>, <c>withEmail</c> over linked
///     posts that are not merged, not gone and have a link that is not retired)
///   - <c>totals</c> sums the listed sources (<c>sources</c>, <c>images</c>, <c>bytes</c>, <c>posts</c>); a post linked to several of
///     them counts once
///   - counts only: it never prints an origin URL, a file id, a contact value, post text or any row; an error names the failing
///     argument and nothing else
///   - exit codes: <c>0</c> done, <c>1</c> the store could not be read, <c>2</c> usage
/// </remarks>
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
    /// <returns>Zero on success, one when the store could not be read, and two for invalid arguments.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> arguments, TextWriter output, TextWriter error,
        CancellationToken ct)
    {
        if (arguments is not ["report", ..] || !VerbArguments.TryOptions(arguments.Skip(1).ToArray(), out var options))
            return await UsageAsync(error);
        if (options.Keys.FirstOrDefault(name => name != "sources") is { } unknown)
            return await InvalidAsync(error, "--" + unknown);
        if (!VerbArguments.TryIds(options, "sources", out var only))
            return await InvalidAsync(error, "--sources");

        try
        {
            var report = await ReadAsync(services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), only, ct);
            string line = JsonSerializer.Serialize(report, Json);
            int bytes = Encoding.UTF8.GetByteCount(line);
            if (bytes > ResultLineLimit)
                await error.WriteLineAsync($"The result line is {bytes} bytes; Wheelhouse keeps a last line whole only up to {ResultLineLimit / 1024} KiB. Name fewer sources with --sources.");
            await output.WriteLineAsync(line);

            return 0;
        }
        catch (DbException)
        {
            await error.WriteLineAsync("The store could not be read. Check the SCFD migrations (020-asset-outcomes).");

            return 1;
        }
    }

    private static async Task<Report> ReadAsync(NpgsqlDataSource dataSource, IReadOnlyList<Guid> only, CancellationToken ct)
    {
        var read = await PostgresAssetsReportRepository.ReadAsync(dataSource, only, ct);
        var sources = read.Sources.Select(source => new PostSourceReport(source.PostSourceId, source.Handle, source.Family, ImagesOf(source.Assets),
            Sizes(source.Assets), new Favicon(source.Assets.IsFaviconCopied), Counts(source.Assets))).ToArray();

        return new Report(new DateTimeOffset(read.ReadAt).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture), sources,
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

    private static Images ImagesOf(AssetsModel assets) => new(assets.Jobs, assets.Copied, assets.Due, assets.Deferred, assets.ByOutcome);

    private static Bytes Sizes(AssetsModel assets) => new(assets.Sized, assets.Unsized, assets.Total, assets.Min, assets.Median, assets.Max);

    private static Posts Counts(AssetsModel assets) => new(assets.Posts, assets.PostsWithContact, assets.PostsWithPhone, assets.PostsWithEmail);

    private sealed record Report(string GeneratedAt, IReadOnlyList<PostSourceReport> PostSources, Totals Totals);

    private sealed record PostSourceReport(Guid PostSourceId, string Handle, string Family, Images Images, Bytes Bytes, Favicon Favicon, Posts Posts);

    private sealed record Totals(int PostSources, Images Images, Bytes Bytes, Posts Posts);

    private sealed record Images(long Jobs, long Copied, long Due, long Deferred, SortedDictionary<string, long> ByOutcome);

    private sealed record Bytes(long Sized, long Unsized, long? Total, long? Min, long? Median, long? Max);

    private sealed record Favicon(bool? IsCopied);

    private sealed record Posts(long Total, long WithContact, long WithPhone, long WithEmail);
}
