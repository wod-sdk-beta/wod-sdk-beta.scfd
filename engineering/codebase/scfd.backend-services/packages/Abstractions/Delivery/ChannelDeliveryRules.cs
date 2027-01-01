using System.Text.Json;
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
    internal static DeliveryEventType? Choose(
        DeliveryEventType type,
        bool? verdict,
        bool wasSeen,
        bool isUnmatched,
        bool isStateUpdated,
        PostStatus? status,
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
    internal static bool IsReturning(PostStatus? before, PostStatus? after)
    {
        return after switch
        {
            PostStatus.Live => before is PostStatus.Suspect or PostStatus.Gone,
            PostStatus.Suspect => before == PostStatus.Gone,
            _ => false,
        };
    }

    /// <summary>Tells whether a post judged again has a verdict its subscription does not know yet.</summary>
    /// <param name="verdict">The verdict on the post now, or null when it cannot be judged.</param>
    /// <param name="wasSeen">Whether the subscription already holds the post.</param>
    /// <param name="isUnmatched">Whether the subscription's newest content event of the post is <c>post.unmatched</c>.</param>
    /// <param name="wasPassing">Whether the post passed before the write; it decides for a post never seen.</param>
    internal static bool IsVerdictNew(
        bool? verdict,
        bool wasSeen,
        bool isUnmatched,
        bool wasPassing)
    {
        return verdict is { } isPassing && isPassing != (wasSeen ? !isUnmatched : wasPassing);
    }

    /// <summary>Tells whether a write left what subscriptions judge as it was: the post's content and its links.</summary>
    /// <param name="before">The post before the write.</param>
    /// <param name="after">The post after the write.</param>
    /// <param name="wire">The options an event's payload is written with.</param>
    internal static bool HasSameContent(
        PostModel before,
        PostModel after,
        JsonSerializerOptions wire)
    {
        return before.Links.Select(link => link.Id).ToHashSet().SetEquals(after.Links.Select(link => link.Id))
            && JsonElement.DeepEquals(JsonSerializer.SerializeToElement(before.Base, wire), JsonSerializer.SerializeToElement(after.Base, wire));
    }

    /// <summary>Tells whether a revision differs from the received one only by tags and Layer 2 answers.</summary>
    /// <param name="received">The payload of the subscription's newest event of the post; changed by the call.</param>
    /// <param name="current">The post as an event carries it now; changed by the call.</param>
    /// <remarks>Another set of links is new content, whatever the links say.</remarks>
    internal static bool IsTagOnlyUpdate(JsonNode? received, JsonNode? current)
    {
        return Core(received?["base"]) is { } before && Core(current?["base"]) is { } after && JsonNode.DeepEquals(before, after)
            && LinkIds(received).SetEquals(LinkIds(current));
    }

    private static HashSet<string?> LinkIds(JsonNode? post)
    {
        return [.. (post?["links"] as JsonArray ?? []).Select(link => link?["id"]?.GetValue<string>())];
    }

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
