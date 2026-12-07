using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;

/// <summary>Maps a row of <c>scfd.post_sources</c>.</summary>
internal sealed class PostSourceEntity : IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    public const string TableName = "post_sources";

    /// <inheritdoc />
    public required Guid Id { get; set; }

    public required PostSourceFamily Family { get; set; }

    public required string Handle { get; set; }

    /// <summary>Gets or sets the display name; null shows the handle.</summary>
    public string? DisplayName { get; set; }

    /// <summary>Gets or sets the publisher the source belongs to.</summary>
    public required Guid PostPublisherId { get; set; }

    public required PostSourcePosture Posture { get; set; }

    public required PostSourcePermission Permission { get; set; }

    /// <summary>Gets or sets how a model may process the source's posts (016).</summary>
    public required ModelProcessingMode ModelProcessing { get; set; }

    public required RobotsPolicy RobotsPolicy { get; set; }

    public required short Authority { get; set; }

    public required string RetentionClass { get; set; }

    public Guid? CheckPolicyId { get; set; }

    /// <summary>Gets or sets the jsonb capability policy.</summary>
    public required string CapabilityPolicy { get; set; }

    /// <summary>Gets or sets the catalog entry the source was set up for (019); null for a source declared without one.</summary>
    public string? CatalogKey { get; set; }

    public required PostSourceState State { get; set; }

    public required DateTimeOffset StateSince { get; set; }

    /// <summary>Gets or sets whether the row was declared (058); every writer states true, and nothing reads it yet.</summary>
    public required bool IsDeclared { get; set; }

    /// <inheritdoc />
    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets when the row was last saved; null for a row nothing saved since it got the column (057).</summary>
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <inheritdoc />
    /// <remarks>The pinned sdk's member is not nullable: a null reads as never stamped, so an insert is stamped too.</remarks>
    DateTimeOffset IUpdatedTimeAuditable.UpdatedAt { get => UpdatedAt ?? default; set => UpdatedAt = value; }
}
