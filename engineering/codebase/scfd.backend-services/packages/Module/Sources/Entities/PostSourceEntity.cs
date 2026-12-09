using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

/// <summary>Represents a post source entity.</summary>
internal sealed record PostSourceEntity : IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <summary>Gets or sets the source's unique snake_case key.</summary>
    public required string Key { get; set; }

    /// <summary>Gets or sets the source's type: the platform it publishes on.</summary>
    public required PostSourceType Type { get; set; }

    /// <summary>Gets or sets the source's canonical address.</summary>
    public required string Url { get; set; }

    /// <summary>Gets or sets the way the source is read.</summary>
    public required PostSourceReadMethod ReadMethod { get; set; }

    /// <summary>Gets or sets the source's name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the source's publisher identifier.</summary>
    public required Guid PostPublisherId { get; set; }

    /// <summary>Gets or sets the source's collection permission.</summary>
    public required PostSourcePermission Permission { get; set; }

    /// <summary>Gets or sets the source's model processing mode.</summary>
    public required ModelProcessingModeType ModelProcessingModeType { get; set; }

    /// <summary>Gets or sets the source's policy for <c>robots.txt</c>.</summary>
    public required RobotsPolicyType RobotsPolicyType { get; set; }

    /// <summary>Gets or sets the source's retention class.</summary>
    public required string RetentionClass { get; set; }

    /// <summary>Gets or sets the source's check policy identifier.</summary>
    public Guid? CheckPolicyId { get; set; }

    /// <summary>Gets or sets the source's serialized capability policy.</summary>
    public required string CapabilityPolicy { get; set; }

    /// <summary>Gets or sets the source's catalog entry key.</summary>
    public string? CatalogKey { get; set; }

    /// <summary>Gets or sets the source's state.</summary>
    public required PostSourceStatus Status { get; set; }

    /// <summary>Gets or sets when the source entered its current state.</summary>
    public required DateTimeOffset StateSince { get; set; }

    /// <summary>Gets or sets whether the source is declared.</summary>
    public required bool IsDeclared { get; set; }

    /// <inheritdoc />
    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets when the source was last updated.</summary>
    /// <remarks>A missing value means no update time was recorded.</remarks>
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <inheritdoc />
    DateTimeOffset IUpdatedTimeAuditable.UpdatedAt { get => UpdatedAt ?? default; set => UpdatedAt = value; }
}
