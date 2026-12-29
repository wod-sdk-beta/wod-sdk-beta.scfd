using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

/// <summary>Holds the host's <see cref="IApplicationDeadlineMapper"/> mappers, keyed by reader namespace.</summary>
/// <remarks>A later mapper for one namespace wins. A date is only copied; the reader's evidence stays.</remarks>
public sealed class ApplicationDeadlineMappers
{
    private readonly Dictionary<string, IApplicationDeadlineMapper> mappers = new(StringComparer.Ordinal);

    /// <summary>Initializes the set from its mappers.</summary>
    /// <param name="mappers">The mappers, in registration order.</param>
    public ApplicationDeadlineMappers(IEnumerable<IApplicationDeadlineMapper> mappers)
    {
        ArgumentNullException.ThrowIfNull(mappers);

        foreach (var mapper in mappers)
            this.mappers[mapper.Reader] = mapper;
    }

    /// <summary>Gets the set with no mappers.</summary>
    public static ApplicationDeadlineMappers None { get; } = new([]);

    /// <summary>Registers the host's set once, built from its adapters and mappers when first resolved.</summary>
    internal static IServiceCollection TryAddTo(IServiceCollection services)
    {
        services.TryAddSingleton(provider => new ApplicationDeadlineMappers(provider.GetServices<ISourceAdapter>().OfType<IApplicationDeadlineMapper>()
            .Concat(provider.GetServices<IApplicationDeadlineMapper>())));
        return services;
    }

    /// <summary>Returns the stated application deadline of an Event node, or null when no mapper reads one.</summary>
    /// <param name="schemaOrg">The captured schema.org Event node.</param>
    internal PostDate? Read(JsonElement schemaOrg)
    {
        if (schemaOrg.ValueKind != JsonValueKind.Object) return null;

        foreach (var (reader, mapper) in mappers)
        {
            if (schemaOrg.TryGetProperty(reader, out var evidence) && evidence.ValueKind == JsonValueKind.Object)
                return mapper.Map(evidence) is { } stated && ExtractionRules.Date(stated.Date, DateRoleType.Deadline) is { } date
                    ? date with { Raw = string.IsNullOrWhiteSpace(stated.Raw) ? date.Raw : stated.Raw.Trim(), Status = stated.Status } : null;
        }

        return null;
    }
}
