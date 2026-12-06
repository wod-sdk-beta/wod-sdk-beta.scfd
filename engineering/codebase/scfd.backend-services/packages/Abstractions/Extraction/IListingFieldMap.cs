using System.Text.Json;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Maps one site's native source fields, the <c>source</c> extra of <c>wow2.post.v1</c> with its own schema, to what
/// listing work reads: the deterministic <see cref="ListingProjection"/>, the attribute lines the listing prompt receives and
/// the seller's account type. A source adapter implements it beside its reader, so the engine names no site.</summary>
/// <remarks>Example: a site whose reader writes <c>example.ad.v1</c> maps its rooms, floor and price to the projection and
/// its <c>isBusiness</c> flag to <c>business</c>. The engine keys maps by <see cref="FieldSchema"/>; one schema has one map.</remarks>
public interface IListingFieldMap
{
    /// <summary>Gets the source-fields schema this map reads, such as <c>example.ad.v1</c>.</summary>
    string FieldSchema { get; }

    /// <summary>Gets whether the listing prompt receives the fields' <c>attributes</c> object, one <c>label: value</c> line
    /// per attribute.</summary>
    bool ShouldPromptAttributes { get; }

    /// <summary>Reads the site's own account type of the seller for the listing prompt.</summary>
    /// <param name="fields">The native fields, the <c>fields</c> object of the <c>source</c> extra.</param>
    /// <returns>A site value such as <c>business</c>, <c>private</c>, <c>owner</c> or <c>agent</c>; <c>unknown</c> when the
    /// site has the notion but this post states none; empty when the site has no such notion. It never names a person.</returns>
    string Seller(JsonElement fields);

    /// <summary>Maps the native fields to the listing facts, recording each value's evidence in <paramref name="input"/>.</summary>
    /// <param name="input">The post's native fields with the shared parsing rules and the evidence it records.</param>
    /// <returns>The projection, whose evidence, unknown values, flags and mapping the engine sets from
    /// <paramref name="input"/>; null when the post is no housing listing the map recognizes.</returns>
    ListingProjection? Project(ListingFieldInput input);
}
