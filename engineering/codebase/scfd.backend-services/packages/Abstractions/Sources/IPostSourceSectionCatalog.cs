namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Declares the published content sections a source adapter can discover.</summary>
public interface IPostSourceSectionCatalog
{
    /// <summary>Returns the supported sections without performing network I/O.</summary>
    IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source);
}

/// <summary>Names an adapter-owned section and its locale and entry point.</summary>
public sealed record PostSourceSectionDefinition(string Label, string Url, string Locale)
{
    /// <summary>Gets the stable Posts filter value shared by language variants of this section.</summary>
    public string? Key { get; init; }

    /// <summary>Gets whether each discovered URL must start under the listing path.</summary>
    public bool IsRestrictedToPath { get; init; } = true;

    /// <summary>Gets whether source registration creates a passive pipeline for this section.</summary>
    public bool ShouldRegisterPassivePipeline { get; init; } = true;

    /// <summary>Gets the tags every post this section supplies already carries, or none: the host writes them in code with the
    /// post, so a post whose title and text come only from such sections needs no tagging call.</summary>
    public SectionImpliedTags? ImpliedTags { get; init; }
}

/// <summary>Declares what a source section implies about every post it supplies: the subject type and one taxonomy node.</summary>
/// <remarks>Example: an OLX apartment rental catalog implies <c>listing</c> under <c>real-estate/apartments</c>. The node is a
/// key of the host's taxonomy; a host whose taxonomy lacks it ignores the declaration and tags the post as usual.</remarks>
/// <param name="SubjectType">The subject type, <c>event</c> or <c>listing</c>.</param>
/// <param name="Domain">The taxonomy node, such as <c>real-estate/apartments</c>.</param>
public sealed record SectionImpliedTags(string SubjectType, string Domain);
