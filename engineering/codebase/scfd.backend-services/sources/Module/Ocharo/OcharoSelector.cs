using System.Text.Json;
using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents Ocharo's subscription selector specification.</summary>
public sealed record OcharoSelector
{
    private const string FormatName = "ocharo-selector@1";

    /// <summary>Gets the file's format version.</summary>
    public required string Format { get; init; }

    /// <summary>Gets the selector subscription's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the consumer schema the subscription asks for.</summary>
    public required string Schema { get; init; }

    /// <summary>Gets the subscription's own routing context, such as <c>catalog=ocharo-fashion</c>.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the selector's tag clauses.</summary>
    public required SubscriptionSelector Selector { get; init; }

    /// <summary>Gets whether the selector follows the whole registry.</summary>
    public bool FollowRegistry { get; init; }

    /// <summary>Gets the publisher selections and their context overrides.</summary>
    public required IReadOnlyList<OcharoSelectorContentSource> ContentSources { get; init; }

    /// <summary>Gets the selector compiled into this version of the private source host.</summary>
    public static OcharoSelector Current { get; } = Load();

    /// <summary>Resolves the selector against the provisioned content publishers.</summary>
    /// <param name="publishers">The container's content publishers, matched by key, never by name.</param>
    /// <returns>The selector to subscribe with, or a validation error naming a publisher the container lacks.</returns>
    public Result<SubscriptionSelector> Resolve(IReadOnlyList<ContentPublisherModel> publishers)
    {
        ArgumentNullException.ThrowIfNull(publishers);

        return FollowRegistry ? ResolveRegistry(publishers) : ResolveListed(publishers);
    }

    private Result<SubscriptionSelector> ResolveListed(IReadOnlyList<ContentPublisherModel> publishers)
    {
        var include = new List<SelectorContentSourceRef>();
        foreach (var source in ContentSources)
        {
            var publisher = OcharoContentSourceRegistry.Current.ContentPublishers.Single(publisher => publisher.Id == source.ContentPublisher);
            var stored = publishers.FirstOrDefault(item => item.Key == publisher.Id);

            if (stored is null)
                return Result<SubscriptionSelector>.Fail(AppErrorFactory.Validation(
                    $"Publisher {source.ContentPublisher} is not provisioned in the Ocharo container; run setup with --publisher {source.ContentPublisher}."));

            include.Add(Bind(stored, publisher, source.Context));
        }

        return Result<SubscriptionSelector>.Ok(Selector with { ContentSources = new SelectorContentSources { Include = include } });
    }

    private Result<SubscriptionSelector> ResolveRegistry(IReadOnlyList<ContentPublisherModel> publishers)
    {
        var overrides = ContentSources.ToDictionary(source => source.ContentPublisher, source => source.Context, StringComparer.Ordinal);
        var include = new List<SelectorContentSourceRef>();
        foreach (var publisher in OcharoContentSourceRegistry.Current.ContentPublishers.OrderBy(publisher => publisher.Rank))
        {
            var stored = publishers.FirstOrDefault(item => item.Key == publisher.Id);
            if (stored is not null)
                include.Add(Bind(stored, publisher, overrides.GetValueOrDefault(publisher.Id)));
        }

        return include.Count == 0
            ? Result<SubscriptionSelector>.Fail(AppErrorFactory.Validation(
                "No registry publisher is provisioned in the Ocharo container; run setup."))
            : Result<SubscriptionSelector>.Ok(Selector with { ContentSources = new SelectorContentSources { Include = include } });
    }

    private static SelectorContentSourceRef Bind(ContentPublisherModel stored, OcharoContentPublisher publisher, IReadOnlyDictionary<string, string>? context) =>
        new()
        {
            ContentPublisherId = stored.Id,
            Context = new Dictionary<string, string>(context ?? new Dictionary<string, string>(), StringComparer.Ordinal)
            {
                ["contentPublisher"] = publisher.Id,
                ["sourceName"] = publisher.Name,
            },
        };

    private static OcharoSelector Load()
    {
        using Stream stream = typeof(OcharoSelector).Assembly.GetManifestResourceStream("Ocharo.Selector.json")
            ?? throw new InvalidOperationException("The Ocharo selector is missing.");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        var selector = JsonSerializer.Deserialize<OcharoSelector>(stream, options)
            ?? throw new InvalidOperationException("The Ocharo selector is empty.");
        selector.Validate();
        return selector;
    }

    internal void Validate()
    {
        var contentPublisherIds = OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);

        if (Format != FormatName || !SelectorRules.IsName(Name) || Schema != PostEnvelopeConstants.EventSchema
            || Selector.ContentSources.Include.Count > 0 || Selector.ContentSources.Exclude.Count > 0
            || (ContentSources.Count == 0 && !FollowRegistry) || ContentSources.Select(source => source.ContentPublisher).Distinct(StringComparer.Ordinal).Count() != ContentSources.Count
            || ContentSources.Any(source => !contentPublisherIds.Contains(source.ContentPublisher)))
            throw new InvalidOperationException("The Ocharo selector format, name, schema or publishers are invalid.");
        if (SelectorRules.Validate(Selector) is { } problem)
            throw new InvalidOperationException("The Ocharo selector is invalid: " + problem);
    }
}

/// <summary>Represents a selector's publisher reference and context overrides.</summary>
public sealed record OcharoSelectorContentSource
{
    /// <summary>Gets the registry's publisher id, such as <c>afisha</c>.</summary>
    public required string ContentPublisher { get; init; }

    /// <summary>Gets the publisher's event context defaults, such as <c>defaultKind</c>.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();
}
