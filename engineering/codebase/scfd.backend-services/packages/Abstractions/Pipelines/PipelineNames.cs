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
    /// <remarks>Uses the default texts: the name is stored, and every reader sees the same one.</remarks>
    internal static string? OfSection(
        ContentSourceModel source,
        IReadOnlyList<ContentSourceSectionDefinition> sections,
        PipelineScope scope)
    {
        if (sections.FirstOrDefault(item => ContentSourceQuerySections.IsSameSection(item.Url, scope.Url)) is not { } section)
            return null;

        string label = section.Label.Text;

        if (section.Locale.Length > 0 && sections.Count(item => item.Label.Text == label) > 1)
            label = $"{label} · {ContentSourceFilterTexts.Of(ContentSourcePostFilterKeys.Language, section.Locale).Text}";

        string name = $"{source.Name} · {label}";
        return name.Length <= PipelineConstants.MaxNameLength ? name : label;
    }
}
