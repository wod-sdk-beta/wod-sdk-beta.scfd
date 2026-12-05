using WoW.Two.Sdk.Beta.Be.Data.Abstractions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Rows;

/// <summary>Maps a row of <c>scfd.post_publishers</c>.</summary>
internal sealed class PostPublisherRow : IModificationAuditable
{
    public const string TableName = "post_publishers";

    public required Guid Id { get; set; }

    public required string Key { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    /// <summary>Gets or sets whether the row was declared (058); every writer states true, and nothing reads it yet.</summary>
    public required bool IsDeclared { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets when the row was last saved; null for a row nothing saved since it got the column (057).</summary>
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <inheritdoc />
    /// <remarks>The pinned sdk's member is not nullable: a null reads as never stamped, so an insert is stamped too.</remarks>
    DateTimeOffset IModificationAuditable.UpdatedAt { get => UpdatedAt ?? default; set => UpdatedAt = value; }
}
