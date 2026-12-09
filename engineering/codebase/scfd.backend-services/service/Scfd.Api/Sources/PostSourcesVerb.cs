using System.Text.Json;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Naming;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Api.Sources;

/// <summary>Answers <c>sources processing</c> and <c>sources catalog</c>: reads and sets each source's model-processing mode, and
/// the instance's source catalog, from the deployed host, so a platform job switches sources with no operator token — the verb
/// form of <c>PUT api/post-sources/{id}</c> <c>{ "modelProcessing": … }</c> and of <c>GET|PUT api/post-sources/catalog</c>.</summary>
/// <remarks>
///   - <c>sources catalog [--state new|on|off]</c> lists the catalog's entries (key, catalog, name, kind, hosts, channels, state, who
///     changed it and when, and the sources it set up), <c>sources catalog on &lt;key&gt;</c> turns an entry on, setting a
///     <c>new</c> one up first with schedules and model processing off, and <c>sources catalog off &lt;key&gt;</c> turns it
///     off; each writes one JSON line to stdout: <c>{"entries":[…]}</c> for the list, <c>{"entry":{…}}</c> for a switch
///   - a switch is recorded as changed by <c>operator-key</c>; an unknown key or a set-up that fails exits <c>1</c> with the reason
///     on stderr, and the record stays as it was
///   - <c>sources processing (--source &lt;id|family/handle&gt;... | --publisher &lt;name&gt;...) --mode off|manual|auto</c>
///     sets the mode of every source named; a source is an id or <c>family/handle</c> (<c>site/afisha.uz</c>), a publisher is
///     a post publisher's name without regard to case, and a source named by both is set once
///   - <c>sources processing --list [--source …]... [--publisher …]...</c> writes nothing; with no
///     <c>--source</c> or <c>--publisher</c> it lists every source
///   - the sources are one shared pool, so the verb takes no tenant; a <c>family/handle</c> that matches several sources is refused,
///     and nothing is changed until every selector has resolved
///   - stdout carries one line per source: <c>&lt;id&gt; &lt;family/handle&gt; &lt;old&gt; -&gt; &lt;new&gt;</c> when setting
///     (an unchanged source reads <c>auto -&gt; auto</c> and is not written), <c>&lt;id&gt; &lt;family/handle&gt; &lt;mode&gt;</c>
///     when listing; stderr carries the refusals and a count
///   - exit codes: <c>0</c> done, <c>1</c> refused or nothing selected, <c>2</c> usage
/// </remarks>
public static class PostSourcesVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "sources";

    private const string Usage = """
        Usage: sources processing (--source <id|family/handle>... | --publisher <name>...) --mode <off|manual|auto>
               sources processing --list [--source <id|family/handle>...] [--publisher <name>...]
               sources catalog [--state <new|on|off>]
               sources catalog (on|off) <key>
        """;

    private static readonly JsonSerializerOptions CatalogJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Runs the verb over the host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb's name.</param>
    /// <param name="output">Standard output: one line per source.</param>
    /// <param name="error">Standard error: refusals and a count.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> arguments, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (arguments is ["catalog", ..])
            return await CatalogAsync(services, arguments, output, error, ct);
        if (!TryParse(arguments, out var request))
        {
            await error.WriteLineAsync(Usage);

            return 2;
        }

        await using var scope = services.CreateAsyncScope();

        if (scope.ServiceProvider.GetService<IRegistrationBroker>() is not { } registry)
        {
            await error.WriteLineAsync("sources processing runs on the internal source host; Scfd:Sources:Audience is public.");

            return 1;
        }

        try
        {
            var all = await ReadAsync(registry, ct);
            var selected = Select(all, request);

            if (selected.Count == 0)
                throw new Refusal("No source is selected.");

            if (request.IsList)
            {
                foreach (var entry in selected)
                    await output.WriteLineAsync($"{entry.PostSource.Id:D} {entry.Label} {Format(entry.PostSource.ModelProcessingModeType)}");

                return 0;
            }

            var mode = request.ModeType!.Value;
            int changed = 0;
            foreach (var entry in selected)
            {
                var old = entry.PostSource.ModelProcessingModeType;
                if (old != mode)
                {
                    Value(await registry.UpdatePostSourceAsync(entry.PostSource.Id, new() { ModelProcessingModeType = mode }, ct));
                    changed++;
                }
                await output.WriteLineAsync($"{entry.PostSource.Id:D} {entry.Label} {Format(old)} -> {Format(mode)}");
            }
            await error.WriteLineAsync($"{changed} of {selected.Count} source(s) changed to {Format(mode)}");

            return 0;
        }
        catch (Refusal refusal)
        {
            await error.WriteLineAsync("sources processing: " + refusal.Message);

            return 1;
        }
    }

    private static async Task<int> CatalogAsync(IServiceProvider services, IReadOnlyList<string> arguments, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        CatalogStatus? state = null;
        string? key = null;
        bool? isTurnedOn = null;
        switch (arguments)
        {
            case ["catalog"]:
                break;
            case ["catalog", "--state", var value] when Enum.TryParse<CatalogStatus>(value, ignoreCase: true, out var parsed)
                && Enum.IsDefined(parsed) && value.All(char.IsLetter):
                state = parsed;
                break;
            case ["catalog", "on" or "off", var entry] when !string.IsNullOrWhiteSpace(entry) && !entry.StartsWith("--", StringComparison.Ordinal):
                key = entry;
                isTurnedOn = arguments[1] == "on";
                break;
            default:
                await error.WriteLineAsync(Usage);

                return 2;
        }

        await using var scope = services.CreateAsyncScope();

        if (scope.ServiceProvider.GetService<PostSourceCatalogBroker>() is not { } broker)
        {
            await error.WriteLineAsync("sources catalog runs on the internal source host; Scfd:Sources:Audience is public.");

            return 1;
        }

        if (key is null)
        {
            var entries = (await broker.ListAsync(ct)).Where(entry => state is null || entry.Status == state).ToArray();
            await output.WriteLineAsync(JsonSerializer.Serialize(new { entries }, CatalogJson));
            await error.WriteLineAsync($"{entries.Length} catalog entr{(entries.Length == 1 ? "y" : "ies")}");

            return 0;
        }

        var result = await broker.SwitchAsync(key, isTurnedOn!.Value, PostSourceCatalogConstants.UpdatedByOperatorKey, ct);

        if (result is not Result<CatalogPostSourceModel>.Success { Value: var switched })
        {
            await error.WriteLineAsync($"sources catalog {(isTurnedOn.Value ? "on" : "off")}: " + ((Result<CatalogPostSourceModel>.Failure)result).Error.Message);

            return 1;
        }

        await output.WriteLineAsync(JsonSerializer.Serialize(new { entry = switched }, CatalogJson));
        await error.WriteLineAsync($"{switched.Key} is {switched.Status.ToString().ToLowerInvariant()}");

        return 0;
    }

    /// <summary>Reads a mode as the verbs spell it: <c>off</c>, <c>manual</c> or <c>auto</c>, in any case.</summary>
    /// <param name="value">The argument.</param>
    /// <param name="mode">The mode when the argument names one.</param>
    /// <returns>Whether the argument names a mode.</returns>
    internal static bool TryParseMode(string? value, out ModelProcessingModeType mode)
    {
        foreach (var candidate in Enum.GetValues<ModelProcessingModeType>())
        {
            if (string.Equals(Format(candidate), value, StringComparison.OrdinalIgnoreCase))
            {
                mode = candidate;
                return true;
            }
        }
        mode = default;
        return false;
    }

    private static string Format(ModelProcessingModeType mode) => mode.ToString().ToLowerInvariant();

    private static string Label(PostSourceModel source) =>
        CaseMapper.ToSnakeCase(source.Family.ToString()) + "/" + source.Handle;

    private static async Task<List<Entry>> ReadAsync(IRegistrationBroker registry, CancellationToken ct)
    {
        var publishers = Value(await registry.ListPostPublishersAsync(ct)).ToDictionary(publisher => publisher.Id, publisher => publisher.Name);
        var entries = Value(await registry.ListPostSourcesAsync(ct))
            .Select(source => new Entry(source, Label(source), publishers.GetValueOrDefault(source.PostPublisherId)));

        return entries.OrderBy(entry => entry.Label, StringComparer.Ordinal).ThenBy(entry => entry.PostSource.Id).ToList();
    }

    private static List<Entry> Select(List<Entry> all, Request request)
    {
        if (request.PostSources.Count == 0 && request.PostPublishers.Count == 0)
            return all;

        var chosen = new HashSet<Guid>();
        foreach (var token in request.PostSources)
        {
            var matches = (Guid.TryParseExact(token, "D", out var id)
                ? all.Where(entry => entry.PostSource.Id == id)
                : all.Where(entry => string.Equals(entry.Label, token, StringComparison.OrdinalIgnoreCase))).ToList();

            if (matches.Count == 0)
                throw new Refusal($"No source matches '{token}'.");
            if (matches.Count > 1)
                throw new Refusal($"'{token}' matches {matches.Count} sources ({string.Join(", ", matches.Select(entry => entry.PostSource.Id.ToString("D")))}); "
                    + "name one by its id.");

            chosen.Add(matches[0].PostSource.Id);
        }
        foreach (var name in request.PostPublishers)
        {
            var matches = all.Where(entry => string.Equals(entry.PublisherName, name, StringComparison.OrdinalIgnoreCase)).ToList();

            if (matches.Count == 0)
                throw new Refusal($"No post publisher named '{name}' holds a source.");

            chosen.UnionWith(matches.Select(entry => entry.PostSource.Id));
        }

        return all.Where(entry => chosen.Contains(entry.PostSource.Id)).ToList();
    }

    private static bool TryParse(IReadOnlyList<string> arguments, out Request request)
    {
        request = new();

        if (arguments is not ["processing", ..])
            return false;

        for (var index = 1; index < arguments.Count; index++)
        {
            string? next = index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(arguments[index + 1]) ? arguments[index + 1] : null;
            switch (arguments[index])
            {
                case "--list" when !request.IsList:
                    request.IsList = true;
                    break;
                case "--source" when next is not null:
                    request.PostSources.Add(next);
                    index++;
                    break;
                case "--publisher" when next is not null:
                    request.PostPublishers.Add(next);
                    index++;
                    break;
                case "--mode" when next is not null && request.ModeType is null && TryParseMode(next, out var mode):
                    request.ModeType = mode;
                    index++;
                    break;
                default:
                    return false;
            }
        }

        return request.IsList
            ? request.ModeType is null
            : request.ModeType is not null && (request.PostSources.Count > 0 || request.PostPublishers.Count > 0);
    }

    private static T Value<T>(Result<T> result) where T : notnull => result switch
    {
        Result<T>.Success success => success.Value,
        Result<T>.Failure failure => throw new Refusal(failure.Error.Message),
        _ => throw new InvalidOperationException("Unexpected registry result."),
    };

    private sealed class Request
    {
        internal bool IsList { get; set; }
        internal List<string> PostSources { get; } = [];
        internal List<string> PostPublishers { get; } = [];
        internal ModelProcessingModeType? ModeType { get; set; }
    }

    private sealed record Entry(PostSourceModel PostSource, string Label, string? PublisherName);

    private sealed class Refusal(string message) : Exception(message);
}
