using System.Globalization;
using Microsoft.Extensions.Configuration;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Holds catalog collection options for a source pipeline.</summary>
public sealed class SourceCollectionPipelineOptions
{
    /// <summary>Holds the configuration section prefix for named source pipelines.</summary>
    public const string SectionPrefix = "Sources:Pipelines";

    /// <summary>Gets or sets the key of the registry's broker, such as <c>olx_uz_website</c>.</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>Gets or sets the pipeline's catalog request.</summary>
    public SourceGetAllRequest? Request { get; set; }

    /// <summary>Gets or sets the maximum number of catalog pages per run.</summary>
    public int MaxPages { get; set; } = 1;

    /// <summary>Gets or sets whether each new ad is read in full before the handler gets it.</summary>
    public bool Details { get; set; } = true;

    /// <summary>Gets or sets the automatic run interval, or null for on-demand runs.</summary>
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
