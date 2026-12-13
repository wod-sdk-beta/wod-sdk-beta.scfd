using System.Text.Json;
using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Api.Sources;

/// <summary>Answers <c>sources processing --list</c> and <c>sources catalog</c> on the deployed host.</summary>
/// <remarks>Described in <c>scfd.backend-services/service/Scfd.Api/Sources/sources.md</c>.</remarks>
public static class PostSourcesVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "sources";

    private const string Usage = """
        Usage: sources processing --list [--source <id|key>...] [--publisher <name>...]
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

            foreach (var entry in selected)
                await output.WriteLineAsync($"{entry.PostSource.Id:D} {entry.Label} {Format(entry.PostSource.ModelProcessingModeType)}");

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

    private static string Format(ModelProcessingModeType mode) => mode.ToString().ToLowerInvariant();

    private static string Label(PostSourceModel source) =>
        source.Key ?? source.Id.ToString("D");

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

        if (arguments is not ["processing", "--list", ..])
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
                default:
                    return false;
            }
        }

        return request.IsList;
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
    }

    private sealed record Entry(PostSourceModel PostSource, string Label, string? PublisherName);

    private sealed class Refusal(string message) : Exception(message);
}
