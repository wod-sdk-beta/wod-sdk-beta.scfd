namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;

/// <summary>Maps a row of <c>scfd.catalog_sources</c>: the instance's decision on one catalog entry (019).</summary>
internal sealed class CatalogRecordEntity
{
    public const string TableName = "catalog_sources";

    public required string Key { get; set; }

    public required bool IsTurnedOn { get; set; }

    public required DateTimeOffset UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }
}
