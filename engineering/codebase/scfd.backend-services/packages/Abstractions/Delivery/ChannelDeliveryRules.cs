using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Picks the log event of a pipeline subscription for one post write; pure.</summary>
/// <remarks>The module and the fake share it, as they share <see cref="SubscriptionSelectorMatcher"/>.</remarks>
internal static class ChannelDeliveryRules
{
    /// <summary>Chooses what one channel subscription receives for a post write, or null for nothing.</summary>
    /// <param name="type">The write's own type.</param>
    /// <param name="verdict">Whether the revision passes the section and filter; null when it cannot be judged.</param>
    /// <param name="wasSeen">Whether the subscription already holds the post.</param>
    /// <param name="isUnmatched">Whether the subscription's newest record of the post is <c>post.unmatched</c>.</param>
    /// <param name="isStateUpdated">Whether the post's state differs from the subscription's newest record.</param>
    /// <param name="status">The post's status after the write, or null when it is merged into another post.</param>
    /// <param name="isArriving">Whether this write finds the post for the pipeline, or brings the post back.</param>
    /// <remarks>A passing revision goes out; a held post's first failure goes out as <c>post.unmatched</c>.</remarks>
    internal static DeliveryEventType? Choose(DeliveryEventType type, bool? verdict, bool wasSeen, bool isUnmatched, bool isStateUpdated, PostStatus? status,
        bool isArriving)
    {
        bool isLifecycle = type is DeliveryEventType.LinkState or DeliveryEventType.PostMerged or DeliveryEventType.PostUnmerged
            or DeliveryEventType.PostPurged or DeliveryEventType.PostRelisted or DeliveryEventType.PostUnmatched;

        // An unseen post starts with its content, while it is there to read; a lifecycle write announces only its return.
        if (!wasSeen)
            return verdict != true ? null
                : isLifecycle ? isArriving && status == PostStatus.Live ? DeliveryEventType.PostNew : null
                : status is PostStatus.Live or PostStatus.Suspect ? isArriving ? DeliveryEventType.PostNew : type
                : null;

        return verdict == true || isLifecycle ? type
            : isUnmatched ? null
            : verdict == false ? DeliveryEventType.PostUnmatched
            : isStateUpdated ? type
            : null;
    }

    /// <summary>Tells whether a write brings a suspect or gone post back, whichever of its links did it.</summary>
    /// <param name="before">The post's status before the write, or null when nothing was resolved.</param>
    /// <param name="after">The post's status after the write, or null when it is merged into another post.</param>
    internal static bool IsReturning(PostStatus? before, PostStatus? after) => after switch
    {
        PostStatus.Live => before is PostStatus.Suspect or PostStatus.Gone,
        PostStatus.Suspect => before == PostStatus.Gone,
        _ => false,
    };

    /// <summary>Tells whether a revision differs from the received one only by tags and Layer 2 answers.</summary>
    /// <param name="received">The <c>base</c> of the subscription's newest event of the post; changed by the call.</param>
    /// <param name="current">The post's current <c>base</c>; changed by the call.</param>
    internal static bool IsTagOnlyUpdate(JsonNode? received, JsonNode? current) =>
        Core(received) is { } before && Core(current) is { } after && JsonNode.DeepEquals(before, after);

    private static JsonObject? Core(JsonNode? node)
    {
        if (node is not JsonObject post)
            return null;

        post.Remove("tags");
        post.Remove("formatType");
        if (post["extras"] is JsonObject extras)
        {
            extras.Remove("postTags");
            extras.Remove("listingAi");
            if (extras.Count == 0)
                post.Remove("extras");
        }

        return post;
    }
}
