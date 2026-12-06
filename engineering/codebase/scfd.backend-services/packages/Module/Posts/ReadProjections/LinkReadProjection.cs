using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts.ReadProjections;

/// <summary>Represents a link as a capture finds it by its source-local key: its post, latest content and state.</summary>
internal sealed record LinkReadProjection(Guid Id, Guid PostId, byte[]? Hash, LinkState State, DateTimeOffset? CapturedAtUtc, DateTimeOffset StateSinceUtc);
