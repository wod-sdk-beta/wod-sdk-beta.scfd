namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Rows;

/// <summary>Maps a row of <c>scfd.post_publishers</c>.</summary>
internal sealed class PostPublisherRow
{
    public const string TableName = "post_publishers";

    public required Guid Id { get; set; }

    public required string Key { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }
}
