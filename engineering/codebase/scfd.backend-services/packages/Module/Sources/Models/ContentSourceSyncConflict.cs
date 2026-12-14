using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;

/// <summary>Represents a declared content source the sync leaves unwritten, with the reason.</summary>
public sealed record ContentSourceSyncConflict
{
    /// <summary>Gets the source's key.</summary>
    public required ContentSourceKey Key { get; init; }

    /// <summary>Gets the reason the source stays as stored.</summary>
    public required AppError Error { get; init; }
}
