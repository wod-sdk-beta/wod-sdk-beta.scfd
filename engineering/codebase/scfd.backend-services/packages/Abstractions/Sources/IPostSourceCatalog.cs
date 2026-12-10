using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Declares one catalog of registered sources an instance may turn on.</summary>
/// <remarks>Entries and keys perform no network I/O.</remarks>
public interface IPostSourceCatalog
{
    /// <summary>Gets the catalog's key, the first segment of its entries' keys, such as <c>events</c>.</summary>
    string Key { get; }

    /// <summary>Lists every entry of the catalog, in the order the console shows them.</summary>
    IReadOnlyList<CatalogEntry> Entries();

    /// <summary>Provisions the sources of an entry that has none, with schedules and model processing off.</summary>
    /// <param name="entryKey">The entry's key.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The entry's sources after the call; a failure carries the reason and records nothing.</returns>
    Task<Result<CatalogSetUp>> SetUpAsync(string entryKey, CancellationToken cancellationToken = default);

    /// <summary>Finds the stored sources of this catalog's entries, by key, else by type and address.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>One link per source and entry; a source no entry names is left out.</returns>
    Task<IReadOnlyList<CatalogPostSourceLink>> FindPostSourcesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Represents one entry of a catalog: the unit an instance turns on or off.</summary>
public sealed record CatalogEntry
{
    /// <summary>Gets the entry's key, such as <c>events.{postPublisherId}</c>.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the key of the catalog the entry belongs to.</summary>
    public required string Catalog { get; init; }

    /// <summary>Gets the name the console shows: a publisher or a site.</summary>
    public required string Name { get; init; }

    /// <summary>Gets a short description, when the catalog has one.</summary>
    public string? Description { get; init; }

    /// <summary>Gets what the entry collects.</summary>
    public required CatalogType Type { get; init; }

    /// <summary>Gets the hosts the entry's sources read, one per type and address.</summary>
    public required IReadOnlyList<CatalogHost> Hosts { get; init; }

    /// <summary>Gets how many channels or searches turn on and off with the entry.</summary>
    public required int Channels { get; init; }
}

/// <summary>Refers to what a catalog entry collects.</summary>
public enum CatalogType
{
    /// <summary>Events, such as an event publisher's listings.</summary>
    Events,

    /// <summary>Marketplace listings, such as rental ads.</summary>
    Listings,
}

/// <summary>Represents a host a catalog entry reads: the type and address its source row carries.</summary>
/// <param name="Type">The platform the source publishes on.</param>
/// <param name="Url">The source's canonical address.</param>
public sealed record CatalogHost(PostSourceType Type, Uri Url);

/// <summary>Represents the sources one entry covers after its set-up.</summary>
/// <param name="PostSourceIds">The sources, one per host the set-up created or found.</param>
public sealed record CatalogSetUp(IReadOnlyList<Guid> PostSourceIds);

/// <summary>Represents a stored source that belongs to a catalog entry.</summary>
/// <param name="EntryKey">The entry's key.</param>
/// <param name="PostSourceId">The stored source.</param>
public sealed record CatalogPostSourceLink(string EntryKey, Guid PostSourceId);
