using System.Text.Json;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Ocharo;

/// <summary>Ocharo's one selector subscription as the image ships it: the clauses Ocharo follows and the registry
/// publishers whose posts count, read from <c>ocharo-selector.json</c>. Listing it has no network or storage side effects.</summary>
/// <remarks>The file names publishers by registry id, or follows the whole registry (<see cref="FollowRegistry"/>);
/// <see cref="Resolve"/> turns them into the post publishers of one container, so the same file serves every target. A
/// client's later edits to the stored selector are never overwritten unless setup is asked to reset it.</remarks>
public sealed record OcharoSelector
{
    private const string FormatName = "ocharo-selector@1";

    /// <summary>Gets the file's format version.</summary>
    public required string Format { get; init; }

    /// <summary>Gets the selector subscription's name, which Events binds an intake source to as <c>selector:{name}</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the consumer schema the subscription asks for.</summary>
    public required string Schema { get; init; }

    /// <summary>Gets the subscription's own routing context, such as <c>catalog=ocharo-fashion</c>.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the tag clauses, with no source refs: the publishers are <see cref="PostSources"/> until
    /// <see cref="Resolve"/> binds them to a container.</summary>
    public required SubscriptionSelector Selector { get; init; }

    /// <summary>Gets whether the selector follows every registry publisher the container provisions, not only the ones
    /// <see cref="PostSources"/> list. <see cref="Resolve"/> then binds each post publisher of the container whose key is a
    /// registry publisher's id, in the registry's rank order, and a <see cref="PostSources"/> entry only adds its context to its
    /// publisher. False, the default, binds exactly the listed publishers.</summary>
    public bool FollowRegistry { get; init; }

    /// <summary>Gets the registry publishers the selector follows, in the order their refs are written; with
    /// <see cref="FollowRegistry"/> the entries are per-publisher context overrides, such as <c>defaultKind</c>, and the
    /// list may be empty.</summary>
    public required IReadOnlyList<OcharoSelectorPostSource> PostSources { get; init; }

    /// <summary>Gets the selector compiled into this version of the private source host.</summary>
    public static OcharoSelector Current { get; } = Load();

    /// <summary>Returns the selector with each publisher bound to the container's post publisher of that key, adding the
    /// registry's <c>postPublisher</c> (id) and <c>sourceName</c> (publisher name) to that ref's context.</summary>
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

/// <summary>One registry publisher a selector follows, and the defaults its events carry.</summary>
public sealed record OcharoSelectorPostSource
{
    /// <summary>Gets the registry's publisher id, such as <c>afisha</c>.</summary>
    public required string PostPublisher { get; init; }

    /// <summary>Gets the opaque defaults the publisher's events add to their payload context, such as
    /// <c>{"defaultKind":"trade-fair"}</c>.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();
}
