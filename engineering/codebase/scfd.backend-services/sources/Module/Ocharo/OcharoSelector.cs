using System.Text.Json;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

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
    public required IReadOnlyList<OcharoSelectorPostSource> PostSources { get; init; }

    /// <summary>Gets the selector compiled into this version of the private source host.</summary>
    public static OcharoSelector Current { get; } = Load();

    /// <summary>Resolves the selector against the provisioned post publishers.</summary>
    /// <remarks>
    /// - A selector following the whole registry uses any listed entries as per-publisher context overrides.
    /// - Every resolved reference carries the registry's <c>postPublisher</c> ID and <c>sourceName</c>.
    /// </remarks>
    /// <param name="publishers">The post publishers of the Ocharo container; a publisher is matched by its key, the
    /// registry's publisher id, never by name.</param>
    /// <returns>The selector to subscribe with. A listed selector binds the publishers <see cref="PostSources"/> list, in that
    /// order, and answers a validation error naming the first one the container lacks. A selector that follows the
    /// registry binds every provisioned publisher in registry rank order, skips a listed one that is not provisioned and
    /// answers a validation error when the container holds none.</returns>
    public Result<SubscriptionSelector> Resolve(IReadOnlyList<PostPublisherModel> publishers)
    {
        ArgumentNullException.ThrowIfNull(publishers);

        return FollowRegistry ? ResolveRegistry(publishers) : ResolveListed(publishers);
    }

    private Result<SubscriptionSelector> ResolveListed(IReadOnlyList<PostPublisherModel> publishers)
    {
        var include = new List<SelectorPostSourceRef>();
        foreach (var source in PostSources)
        {
            var publisher = OcharoPostSourceRegistry.Current.PostPublishers.Single(publisher => publisher.Id == source.PostPublisher);
            var stored = publishers.FirstOrDefault(item => item.Key == publisher.Id);

            if (stored is null)
                return Result<SubscriptionSelector>.Fail(AppErrorFactory.Validation(
                    $"Publisher {source.PostPublisher} is not provisioned in the Ocharo container; run setup with --publisher {source.PostPublisher}."));

            include.Add(Bind(stored, publisher, source.Context));
        }

        return Result<SubscriptionSelector>.Ok(Selector with { PostSources = new SelectorPostSources { Include = include } });
    }

    private Result<SubscriptionSelector> ResolveRegistry(IReadOnlyList<PostPublisherModel> publishers)
    {
        var overrides = PostSources.ToDictionary(source => source.PostPublisher, source => source.Context, StringComparer.Ordinal);
        var include = new List<SelectorPostSourceRef>();
        foreach (var publisher in OcharoPostSourceRegistry.Current.PostPublishers.OrderBy(publisher => publisher.Rank))
        {
            var stored = publishers.FirstOrDefault(item => item.Key == publisher.Id);
            if (stored is not null)
                include.Add(Bind(stored, publisher, overrides.GetValueOrDefault(publisher.Id)));
        }

        return include.Count == 0
            ? Result<SubscriptionSelector>.Fail(AppErrorFactory.Validation(
                "No registry publisher is provisioned in the Ocharo container; run setup."))
            : Result<SubscriptionSelector>.Ok(Selector with { PostSources = new SelectorPostSources { Include = include } });
    }

    private static SelectorPostSourceRef Bind(PostPublisherModel stored, OcharoPostPublisher publisher, IReadOnlyDictionary<string, string>? context) =>
        new()
        {
            PostPublisherId = stored.Id,
            Context = new Dictionary<string, string>(context ?? new Dictionary<string, string>(), StringComparer.Ordinal)
            {
                ["postPublisher"] = publisher.Id,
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
        var postPublisherIds = OcharoPostSourceRegistry.Current.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);

        if (Format != FormatName || !SelectorRules.IsName(Name) || Schema != PostEnvelopeConstants.EventSchema
            || Selector.PostSources.Include.Count > 0 || Selector.PostSources.Exclude.Count > 0
            || (PostSources.Count == 0 && !FollowRegistry) || PostSources.Select(source => source.PostPublisher).Distinct(StringComparer.Ordinal).Count() != PostSources.Count
            || PostSources.Any(source => !postPublisherIds.Contains(source.PostPublisher)))
            throw new InvalidOperationException("The Ocharo selector format, name, schema or publishers are invalid.");
        if (SelectorRules.Validate(Selector) is { } problem)
            throw new InvalidOperationException("The Ocharo selector is invalid: " + problem);
    }
}

/// <summary>Represents a selector's publisher reference and context overrides.</summary>
public sealed record OcharoSelectorPostSource
{
    /// <summary>Gets the registry's publisher id, such as <c>afisha</c>.</summary>
    public required string PostPublisher { get; init; }

    /// <summary>Gets the publisher's event context defaults, such as <c>defaultKind</c>.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();
}
