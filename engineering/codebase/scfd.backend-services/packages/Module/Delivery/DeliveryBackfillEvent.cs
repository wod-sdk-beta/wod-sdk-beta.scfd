using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Holds one <c>post.new</c> event of a subscription's backfill.</summary>
/// <param name="Post">The post revision the event carries.</param>
/// <param name="Matched">The verdict json of a selector subscription, or null.</param>
internal readonly record struct DeliveryBackfillEvent(PostModel Post, string? Matched = null);
