namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents a catalog read request of a registry with categories: the category is an enum member.</summary>
/// <typeparam name="TExternal">The registry's external enum, such as <c>OlxExternalCategoryType</c>.</typeparam>
/// <typeparam name="TInternal">The registry's internal enum, such as <c>OlxInternalCategoryType</c>.</typeparam>
/// <remarks>Set at most one of <see cref="ExternalCategory"/> and <see cref="InternalCategory"/>.</remarks>
public record SourceGetAllRequest<TExternal, TInternal> : SourceGetAllRequest
    where TExternal : struct, Enum
    where TInternal : struct, Enum
{
    /// <summary>Gets the registry's own category; a retired one reads its live successors.</summary>
    public TExternal? ExternalCategory { get; init; }

    /// <summary>Gets the curated internal category; it reads every live route it covers.</summary>
    public TInternal? InternalCategory { get; init; }

    /// <inheritdoc />
    public override bool HasCategory => ExternalCategory.HasValue || InternalCategory.HasValue;
}
