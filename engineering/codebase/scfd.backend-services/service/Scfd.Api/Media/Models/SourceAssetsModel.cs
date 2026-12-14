namespace Scfd.Api.Media.Models;

/// <summary>Represents one active source an assets report lists, with what the store holds for it.</summary>
internal sealed record SourceAssetsModel
{
    /// <summary>Gets the source.</summary>
    public required Guid ContentSourceId { get; init; }

    /// <summary>Gets the source's key.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the source's type: the stored label, such as <c>web</c>.</summary>
    public required string Type { get; init; }

    /// <summary>Gets what the store holds for the source.</summary>
    public required AssetsModel Assets { get; init; }
}
