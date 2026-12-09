namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.Enums;

/// <summary>Refers to what a subscription's log holds of one post, read from its newest content record.</summary>
public enum PostHoldStatus
{
    /// <summary>Refers to a log that holds no content record of the post.</summary>
    None,

    /// <summary>Refers to a log whose newest content record is <c>post.unmatched</c>.</summary>
    Unmatched,

    /// <summary>Refers to a log whose newest content record delivers the post.</summary>
    Held,
}
