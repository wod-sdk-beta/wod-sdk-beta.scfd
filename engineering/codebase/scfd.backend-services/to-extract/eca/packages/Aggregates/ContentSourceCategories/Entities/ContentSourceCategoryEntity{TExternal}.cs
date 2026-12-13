namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;

/// <summary>Represents one external category of one content source, as the source's own enum member.</summary>
/// <typeparam name="TExternal">The source's external enum, such as <c>OlxExternalCategoryType</c>.</typeparam>
/// <remarks>The closed generic type is each source's entity; no class is written per source.</remarks>
public sealed record ContentSourceCategoryEntity<TExternal> : ContentSourceCategoryEntity
    where TExternal : struct, Enum
{
    /// <summary>Gets or sets the external category, the member whose route the row holds.</summary>
    public required TExternal External { get; set; }
}
