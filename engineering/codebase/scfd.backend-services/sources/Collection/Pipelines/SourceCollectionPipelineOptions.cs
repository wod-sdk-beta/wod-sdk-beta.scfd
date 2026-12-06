using System.Globalization;
using Microsoft.Extensions.Configuration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Configures one named pipeline: the code's values first, then the section <c>Sources:Pipelines:{name}</c>.</summary>
/// <remarks>The section sets <see cref="Source"/>, <see cref="MaxPages"/>, <see cref="Details"/> and <see cref="Interval"/>;
/// the request stays in code.</remarks>
public sealed class SourceCollectionPipelineOptions
{
    /// <summary>The configuration section that holds one subsection per pipeline name.</summary>
    public const string SectionPrefix = "Sources:Pipelines";

    /// <summary>Gets or sets the key of the registry's broker, such as <c>olx-uz</c>.</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>Gets or sets the catalog request the pipeline walks; its cursor is ignored.</summary>
    public SourceGetAllRequest? Request { get; set; }

    /// <summary>Gets or sets the most catalog pages one run reads, from 1 to 1,000.</summary>
    public int MaxPages { get; set; } = 1;

    /// <summary>Gets or sets whether each new ad is read in full before the handler gets it.</summary>
    public bool Details { get; set; } = true;

    /// <summary>Gets or sets how often the pipeline runs on its own, at least a minute; <see langword="null"/> runs it on demand only.</summary>
    public TimeSpan? Interval { get; set; }

    internal static void Bind(IConfigurationSection? section, SourceCollectionPipelineOptions options)
    {
        if (section is null || !section.Exists())
            return;
        if (section[nameof(Source)] is { Length: > 0 } source)
            options.Source = source;
        if (int.TryParse(section[nameof(MaxPages)], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pages))
            options.MaxPages = pages;
        if (bool.TryParse(section[nameof(Details)], out bool details))
            options.Details = details;
        if (section[nameof(Interval)] is { } interval)
            options.Interval = TimeSpan.TryParse(interval, CultureInfo.InvariantCulture, out var every) && every > TimeSpan.Zero ? every : null;
    }
}
