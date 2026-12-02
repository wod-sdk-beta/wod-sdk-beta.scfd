using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Scfd.Api.Configurations;
using Microsoft.EntityFrameworkCore;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;

namespace Scfd.Api.Subjects;

/// <summary>Operates the subject layer: resolves a post, queues stored answers, reads, searches, merges and splits subjects,
/// lists a subject's posts and a calendar, and reports.</summary>
/// <remarks>
///   - <c>resolve --post &lt;id&gt; [--dry-run]</c> binds a post's done extraction answers now; a dry run writes nothing
///   - <c>backfill [--since &lt;date&gt;] [--limit N]</c> queues posts whose answers have no relation or flag yet
///   - <c>show --id &lt;id&gt;</c> prints the subject, its occurrences by year and each relation's post, role and source
///   - <c>search --q &lt;text&gt; [--type event|listing] [--domain &lt;key&gt;] [--limit N]</c> prints subjects whose name
///     or alias is similar, with their years
///   - <c>merge --from &lt;id&gt; --into &lt;id&gt;</c> and <c>split --a &lt;id&gt; --b &lt;id&gt;</c> correct subjects
///   - <c>posts --id &lt;id&gt; [--year N] [--role R] [--limit N] [--cursor C]</c> prints one page of the subject's posts
///     from every source, newest posted first, as <c>GET api/subjects/{id}/posts</c> does: role, source, link, posted date
///     and title
///   - <c>calendar --from &lt;date&gt; --to &lt;date&gt; [--container &lt;id&gt;] [--domain &lt;key&gt;] [--type event|listing]</c>
///     prints the occurrences overlapping the window, predicted ones marked, as <c>GET api/subjects/calendar</c> does; the
///     pool container unless one is named
///   - <c>report</c> prints counts by type, cadence and status and the open unsure flags
///   - every sub-command prints one JSON line, except <c>show</c>, <c>search</c>, <c>posts</c> and <c>calendar</c>, which
///     print one JSON document; none prints post text beyond titles
/// </remarks>
public static class SubjectsVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "subjects";

    private const string Usage = """
        Usage: subjects resolve --post <id> [--dry-run]
               subjects backfill [--since <date>] [--limit <n>]
               subjects show --id <id>
               subjects search --q <text> [--type <event|listing>] [--domain <key>] [--limit <n>]
               subjects merge --from <id> --into <id>
               subjects split --a <id> --b <id>
               subjects posts --id <id> [--year <n>] [--role <role>] [--limit <n>] [--cursor <cursor>]
               subjects calendar --from <yyyy-MM-dd> --to <yyyy-MM-dd> [--container <id>] [--domain <key>] [--type <event|listing>]
               subjects report
        """;

    private static readonly JsonSerializerOptions Document = new(JsonOptionsConstants.Default) { WriteIndented = true };

    /// <summary>Runs one sub-command against the built host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb name.</param>
    /// <param name="output">Standard output for the JSON result.</param>
    /// <param name="error">Standard error for usage or a sanitized diagnostic.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>Zero on success, one for a refusal, and two for invalid arguments.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> arguments, TextWriter output, TextWriter error,
        CancellationToken ct)
    {
        if (arguments.Count == 0 || !VerbArguments.TryOptions(arguments.Skip(1).ToArray(), out var options))
            return await UsageAsync(error);

        await using var scope = services.CreateAsyncScope();
        var subjects = scope.ServiceProvider.GetService<ISubjectBroker>();

        if (subjects is null)
        {
            await error.WriteLineAsync("The subject layer is not composed in this host.");

            return 1;
        }

        try
        {
            return arguments[0] switch
            {
                "resolve" => await ResolveAsync(subjects, options, output, error, ct),
                "backfill" => await BackfillAsync(subjects, options, output, error, ct),
                "show" => await ShowAsync(subjects, options, output, error, ct),
                "search" => await SearchAsync(subjects, options, output, error, ct),
                "merge" => await MergeAsync(subjects, options, output, error, ct),
                "split" => await SplitAsync(subjects, options, output, error, ct),
                "posts" => await PostsAsync(subjects, scope.ServiceProvider, options, output, error, ct),
                "calendar" => await CalendarAsync(scope.ServiceProvider, options, output, error, ct),
                "report" => await ReportAsync(subjects, options, output, error, ct),
                _ => await UsageAsync(error),
            };
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException)
        {
            await error.WriteLineAsync("The store could not be reached. Check the SCFD migrations.");

            return 1;
        }
    }

    private static async Task<int> ResolveAsync(ISubjectBroker subjects, IReadOnlyDictionary<string, string?> options, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!VerbArguments.Only(options, "post", "dry-run") || !TryId(options, "post", out var postId))
            return await UsageAsync(error);

        return await WriteAsync(await subjects.ResolveAsync(postId, options.ContainsKey("dry-run"), ct), output, error);
    }

    private static async Task<int> BackfillAsync(ISubjectBroker subjects, IReadOnlyDictionary<string, string?> options, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!VerbArguments.Only(options, "since", "limit") || !VerbArguments.TrySince(options, out var since)
            || !VerbArguments.TryInt(options, "limit", 1000, out var limit))
            return await UsageAsync(error);

        var result = await subjects.BackfillAsync(new SubjectBackfillRequest { SinceUtc = since, Limit = limit }, ct);

        if (result is not Result<int>.Success { Value: var queued })
            return await VerbArguments.RefusedAsync(error, result);

        await output.WriteLineAsync(JsonSerializer.Serialize(new { queued }));

        return 0;
    }

    private static async Task<int> ShowAsync(ISubjectBroker subjects, IReadOnlyDictionary<string, string?> options, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!VerbArguments.Only(options, "id") || !TryId(options, "id", out var id))
            return await UsageAsync(error);

        return await WriteAsync(await subjects.GetAsync(id, ct), output, error, Document);
    }

    private static async Task<int> SearchAsync(ISubjectBroker subjects, IReadOnlyDictionary<string, string?> options, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!VerbArguments.Only(options, "q", "type", "domain", "limit") || options.GetValueOrDefault("q") is not { } query
            || !VerbArguments.TryInt(options, "limit", 20, out var limit))
            return await UsageAsync(error);

        return await WriteAsync(await subjects.SearchAsync(new SubjectSearchRequest
        {
            Query = query, SubjectType = options.GetValueOrDefault("type"), Domain = options.GetValueOrDefault("domain"), Limit = limit,
        }, ct), output, error, Document);
    }

    private static async Task<int> MergeAsync(ISubjectBroker subjects, IReadOnlyDictionary<string, string?> options, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!VerbArguments.Only(options, "from", "into") || !TryId(options, "from", out var from) || !TryId(options, "into", out var into))
            return await UsageAsync(error);

        return await WriteAsync(await subjects.MergeAsync(from, into, ct), output, error);
    }

    private static async Task<int> SplitAsync(ISubjectBroker subjects, IReadOnlyDictionary<string, string?> options, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!VerbArguments.Only(options, "a", "b") || !TryId(options, "a", out var left) || !TryId(options, "b", out var right))
            return await UsageAsync(error);

        return await WriteAsync(await subjects.SplitAsync(left, right, ct), output, error);
    }

    private static async Task<int> PostsAsync(ISubjectBroker subjects, IServiceProvider services, IReadOnlyDictionary<string, string?> options,
        TextWriter output, TextWriter error, CancellationToken ct)
    {
        if (!VerbArguments.Only(options, "id", "year", "role", "limit", "cursor") || !TryId(options, "id", out var id)
            || !VerbArguments.TryInt(options, "limit", SubjectRouteConstants.DefaultPostsLimit, out var limit) || !TryYear(options, out var year))
            return await UsageAsync(error);

        var found = await subjects.GetAsync(id, ct);

        if (found is not Result<SubjectDetailModel>.Success { Value: var detail })
            return await VerbArguments.RefusedAsync(error, found);

        var reads = services.GetRequiredService<ISubjectsBroker>();

        return await WriteAsync(await reads.ListPostsAsync(detail.Subject.ContainerId, id, year, options.GetValueOrDefault("role"), limit,
            options.GetValueOrDefault("cursor"), ct), output, error, Document);
    }

    private static async Task<int> CalendarAsync(IServiceProvider services, IReadOnlyDictionary<string, string?> options, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!VerbArguments.Only(options, "from", "to", "container", "domain", "type") || !TryDay(options, "from", out var from)
            || !TryDay(options, "to", out var to) || options.ContainsKey("container") && !TryId(options, "container", out _))
            return await UsageAsync(error);

        Guid container;
        if (options.ContainsKey("container"))
            TryId(options, "container", out container);
        else if (await services.GetRequiredService<IRegistrationBroker>().ListContainersAsync(null, ct)
                     is Result<IReadOnlyList<ContainerModel>>.Success { Value: var containers }
                 && containers.FirstOrDefault(candidate => candidate.Kind == ContainerKind.Pool) is { } pool)
            container = pool.Id;
        else
        {
            await error.WriteLineAsync("No pool container exists; name one with --container.");

            return 1;
        }

        return await WriteAsync(await services.GetRequiredService<ISubjectsBroker>().CalendarAsync(container, from, to,
            options.GetValueOrDefault("domain"), options.GetValueOrDefault("type"), ct), output, error, Document);
    }

    private static async Task<int> ReportAsync(ISubjectBroker subjects, IReadOnlyDictionary<string, string?> options, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (options.Count > 0)
            return await UsageAsync(error);

        return await WriteAsync(await subjects.ReportAsync(ct), output, error);
    }

    private static async Task<int> WriteAsync<T>(Result<T> result, TextWriter output, TextWriter error, JsonSerializerOptions? json = null)
        where T : notnull
    {
        if (result is not Result<T>.Success { Value: var value })
            return await VerbArguments.RefusedAsync(error, result);

        await output.WriteLineAsync(JsonSerializer.Serialize(value, json ?? JsonOptionsConstants.Default));

        return 0;
    }

    private static bool TryId(IReadOnlyDictionary<string, string?> options, string name, out Guid id) =>
        Guid.TryParseExact(options.GetValueOrDefault(name), "D", out id);

    private static bool TryDay(IReadOnlyDictionary<string, string?> options, string name, out DateOnly day) =>
        DateOnly.TryParseExact(options.GetValueOrDefault(name), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    private static bool TryYear(IReadOnlyDictionary<string, string?> options, out int? year)
    {
        year = null;

        if (!options.TryGetValue("year", out var raw))
            return true;
        if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            return false;

        year = value;
        return true;
    }

    private static async Task<int> UsageAsync(TextWriter error)
    {
        await error.WriteLineAsync(Usage);

        return 2;
    }
}
