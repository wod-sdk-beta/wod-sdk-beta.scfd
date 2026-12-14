namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Declares the published content sections a source adapter can discover.</summary>
public interface IContentSourceSectionCatalog
{
    /// <summary>Returns the supported sections without performing network I/O.</summary>
    IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source);
}

/// <summary>Represents a source section's label, locale and entry point.</summary>
public sealed record ContentSourceSectionDefinition(string Label, string Url, string Locale)
{
    /// <summary>Gets the stable Posts filter value shared by language variants of this section.</summary>
    public string? Key { get; init; }

    /// <summary>Gets whether each discovered URL must start under the listing path.</summary>
    public bool IsRestrictedToPath { get; init; } = true;

    /// <summary>Gets whether source registration creates a passive pipeline for this section.</summary>
    public bool ShouldRegisterPassivePipeline { get; init; } = true;

    /// <summary>Gets the tags the host writes in code on every post this section supplies, or none.</summary>
    public SectionImpliedTags? ImpliedTags { get; init; }
}

/// <summary>Represents a section's implied subject type and taxonomy node.</summary>
/// <remarks>Example: an OLX apartment catalog implies <c>listing</c> under <c>real-estate/apartments</c>.</remarks>
/// <param name="SubjectType">The subject type, <c>event</c> or <c>listing</c>.</param>
/// <param name="Domain">The taxonomy node, such as <c>real-estate/apartments</c>.</param>
public sealed record SectionImpliedTags(string SubjectType, string Domain);
