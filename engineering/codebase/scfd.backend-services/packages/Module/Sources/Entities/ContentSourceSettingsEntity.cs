using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

/// <summary>Represents SCFD's settings and operator state of one content source.</summary>
internal sealed record ContentSourceSettingsEntity : IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; init; }

    /// <summary>Gets the id of the content source the settings belong to.</summary>
    public required Guid ContentSourceId { get; init; }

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

    /// <inheritdoc />
    /// <remarks>Compares stored values without following the source back to its settings.</remarks>
    public bool Equals(ContentSourceSettingsEntity? other) =>
        other is not null
        && Id == other.Id
        && ContentSourceId == other.ContentSourceId
        && ModelProcessingModeType == other.ModelProcessingModeType
        && RobotsPolicyType == other.RobotsPolicyType
        && RetentionClass == other.RetentionClass
        && CapabilityPolicy == other.CapabilityPolicy
        && CatalogKey == other.CatalogKey
        && Status == other.Status
        && StateSince == other.StateSince
        && CreatedAt == other.CreatedAt
        && UpdatedAt == other.UpdatedAt;

    /// <summary>Hashes the two immutable identifiers so edits to the settings leave the hash stable.</summary>
    public override int GetHashCode() => HashCode.Combine(Id, ContentSourceId);

    /// <summary>Returns only the settings id to keep policy data out of diagnostics.</summary>
    public override string ToString() => Id.ToString();
}
