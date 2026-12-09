namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Refers to what a selector says about one revision of a post.</summary>
public enum SelectorVerdictType
{
    /// <summary>The revision passes the selector.</summary>
    Match,

    /// <summary>The revision fails the selector.</summary>
    NoMatch,

    /// <summary>The selector cannot judge yet: the post has no Layer 1 tags, or no subject type while one is required.</summary>
    Pending,
}
