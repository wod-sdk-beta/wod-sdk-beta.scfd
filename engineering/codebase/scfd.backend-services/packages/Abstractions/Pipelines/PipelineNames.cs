using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Names a pipeline its declaration leaves without a name.</summary>
internal static class PipelineNames
{
    /// <summary>Returns the name of the section a scope follows, <c>Afisha · Theatre</c>, or null for another scope.</summary>
    /// <param name="source">The source.</param>
    /// <param name="sections">The sections the source's adapter declares.</param>
    /// <param name="scope">The pipeline's scope.</param>
    internal static string? OfSection(
        ContentSourceModel source,
        IReadOnlyList<ContentSourceSectionDefinition> sections,
        PipelineScope scope)
    {
        if (sections.FirstOrDefault(item => ContentSourceQuerySections.IsSameSection(item.Url, scope.Url)) is not { } section)
            return null;

        string label = section.Label;

        if (section.Locale.Length > 0 && sections.Count(item => item.Label == label) > 1)
            label = $"{label} · {ContentSourceFilterTexts.Of(ContentSourcePostFilterKeys.Language, section.Locale)}";

        string name = $"{source.Name} · {label}";
        return name.Length <= PipelineConstants.MaxNameLength ? name : label;
    }
}
