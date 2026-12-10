using System.Text.Json;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Maps one site's native fields to listing facts; an adapter implements it beside its reader.</summary>
/// <remarks>The engine keys maps by <see cref="FieldSchema"/>; one schema has one map.</remarks>
public interface IListingFieldMap
{
    /// <summary>Gets the source-fields schema this map reads, such as <c>example.ad.v1</c>.</summary>
    string FieldSchema { get; }

    /// <summary>Gets whether the listing prompt receives the fields' <c>attributes</c> object.</summary>
    bool ShouldPromptAttributes { get; }

    /// <summary>Reads the site's own account type of the seller for the listing prompt.</summary>
    /// <param name="fields">The native fields, the <c>fields</c> object of the <c>source</c> extra.</param>
    /// <returns>The site's value; <c>unknown</c> when the post states none; empty without such a notion.</returns>
    string Seller(JsonElement fields);

    /// <summary>Maps the native fields to listing facts, recording evidence in <paramref name="input"/>.</summary>
    /// <param name="input">The post's native fields with the shared parsing rules and the evidence it records.</param>
    /// <returns>The projection; null when the post is no housing listing the map recognizes.</returns>
    ListingProjection? Project(ListingFieldInput input);
}
