namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

/// <summary>Controls model-assisted post search.</summary>
public sealed class PostSearchOptions
{
    /// <summary>Holds the host configuration section for search.</summary>
    public const string SectionName = "Harvest:Search";

    /// <summary>Gets or sets whether to enable AI ranking and optional grounded answers.</summary>
    public bool AnswersEnabled { get; set; }
}
