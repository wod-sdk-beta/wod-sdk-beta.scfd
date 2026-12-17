namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;

/// <summary>Represents what the category range stored, as counts.</summary>
internal sealed record ContentSourceCategorySyncOutcome
{
    /// <summary>Gets the number of category rows inserted.</summary>
    public int Added { get; init; }

    /// <summary>Gets the number of category rows whose route changed.</summary>
    public int Updated { get; init; }
}
