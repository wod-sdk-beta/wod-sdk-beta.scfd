namespace Scfd.Api.Media.Models;

/// <summary>Represents one active source an assets report lists, with what the store holds for it.</summary>
internal sealed record SourceAssetsModel
{
    /// <summary>Gets the source.</summary>
    public required Guid PostSourceId { get; init; }

    /// <summary>Gets the source's handle.</summary>
    public required string Handle { get; init; }

    /// <summary>Gets the source's family.</summary>
    public required string Family { get; init; }

    /// <summary>Gets what the store holds for the source.</summary>
    public required AssetsModel Assets { get; init; }
}
