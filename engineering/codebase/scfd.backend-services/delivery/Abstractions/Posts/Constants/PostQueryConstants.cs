namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;

/// <summary>Holds post query constants: the page limits, the image cap and the day window a post query uses.</summary>
public static class PostQueryConstants
{
    /// <summary>Holds the most posts a post query returns unless the caller asks for fewer.</summary>
    public const int DefaultPostsLimit = 200;

    /// <summary>Holds the most posts a post query may return.</summary>
    public const int MaxPostsLimit = 500;

    /// <summary>Holds the most image URLs a post carries in a post query.</summary>
    public const int MaxPostImages = 20;

    /// <summary>Holds the UTC days a post overview counts new posts over, today included.</summary>
    public const int OverviewDays = 14;
}
