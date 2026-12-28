namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents the defaults SCFD gives a content source the content package sync adds.</summary>
public sealed class ScfdContentSourceOptions
{
    /// <summary>The configuration section the options bind from.</summary>
    public const string SectionName = "Scfd:ContentSources";

    /// <summary>Gets or sets the model processing mode a new source starts with; an import source starts off.</summary>
    public ModelProcessingModeType DefaultModelProcessingMode { get; set; } = ModelProcessingModeType.Off;
}
