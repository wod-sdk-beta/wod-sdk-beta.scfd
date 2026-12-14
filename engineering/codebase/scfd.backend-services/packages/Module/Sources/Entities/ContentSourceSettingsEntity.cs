using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

/// <summary>Represents SCFD's settings and operator state of one content source.</summary>
internal sealed record ContentSourceSettingsEntity : IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <summary>Gets or sets the id of the content source the settings belong to.</summary>
    public required Guid ContentSourceId { get; set; }

    /// <summary>Gets or sets the content source the settings belong to.</summary>
    public ContentSourceEntity? ContentSource { get; set; }

    /// <summary>Gets or sets the source's model processing mode.</summary>
    public required ModelProcessingModeType ModelProcessingModeType { get; set; }

    /// <summary>Gets or sets the source's policy for <c>robots.txt</c>.</summary>
    public required RobotsPolicyType RobotsPolicyType { get; set; }

    /// <summary>Gets or sets the source's retention class.</summary>
    public required string RetentionClass { get; set; }

    /// <summary>Gets or sets the source's serialized capability policy.</summary>
    public required string CapabilityPolicy { get; set; }

    /// <summary>Gets or sets the source's catalog entry key.</summary>
    public string? CatalogKey { get; set; }

    /// <summary>Gets or sets the source's state.</summary>
    public required ContentSourceStatus Status { get; set; }

    /// <summary>Gets or sets when the source entered its current state.</summary>
    public required DateTimeOffset StateSince { get; set; }

    /// <inheritdoc />
    public required DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }
}
