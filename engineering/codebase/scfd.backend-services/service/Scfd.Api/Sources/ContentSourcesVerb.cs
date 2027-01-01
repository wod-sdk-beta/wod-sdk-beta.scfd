using System.Text.Json;
using System.Text.Json.Serialization;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Api.Sources;

/// <summary>Runs source catalog reads and switches on the deployed host.</summary>
/// <remarks>Described in <c>scfd.backend-services/service/Scfd.Api/Sources/sources.md</c>.</remarks>
public static class ContentSourcesVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "sources";

    private const string Usage = """
        Usage: sources catalog [--state <new|on|off>]
               sources catalog (on|off) <key>
        """;

    private static readonly JsonSerializerOptions CatalogJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Runs the verb over the host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb's name.</param>
    /// <param name="output">Standard output: the result line only.</param>
    /// <param name="error">Standard error: refusals and a count.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (arguments is ["catalog", ..])
            return await CatalogAsync(services, arguments, output, error, ct);

        await error.WriteLineAsync(Usage);

        return 2;
    }

    private static async Task<int> CatalogAsync(
        IServiceProvider services,
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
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

        if (scope.ServiceProvider.GetService<ContentSourceCatalogBroker>() is not { } broker)
        {
            await error.WriteLineAsync("sources catalog runs on the internal source host; Scfd:Sources:Audience is public.");

            return 1;
        }
        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        if (key is null)
        {
            var entries = (await broker.GetAllAsync(ct)).Where(entry => state is null || entry.Status == state).ToArray();
            await output.WriteLineAsync(JsonSerializer.Serialize(new { entries }, CatalogJson));
            await error.WriteLineAsync($"{entries.Length} catalog entr{(entries.Length == 1 ? "y" : "ies")}");

            return 0;
        }

        // Turning an entry on sets its sources up from the loaded packages, which a fresh process knows only after the sync.
        if (isTurnedOn is true && !await services.TrySyncContentPackagesAsync("sources catalog", "nothing was switched on", error, ct))
            return 1;

        var result = await broker.SwitchAsync(key, isTurnedOn!.Value, ContentSourceCatalogConstants.UpdatedByOperatorKey, ct);

        if (result is not Result<CatalogContentSourceModel>.Success { Value: var switched })
        {
            await error.WriteLineAsync($"sources catalog {(isTurnedOn.Value ? "on" : "off")}: " + ((Result<CatalogContentSourceModel>.Failure)result).Error.Message);

            return 1;
        }

        await output.WriteLineAsync(JsonSerializer.Serialize(new { entry = switched }, CatalogJson));
        await error.WriteLineAsync($"{switched.Key} is {switched.Status.ToString().ToLowerInvariant()}");

        return 0;
    }
}
