namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;

/// <summary>Holds the format the route of an external content source category follows.</summary>
/// <remarks>Described in <c>engineering/development/source-categories.md</c>.</remarks>
public static class ContentSourceCategoryConstants
{
    /// <summary>Holds the pattern for a route: lowercase slug segments between a leading and a trailing <c>/</c>.</summary>
    public const string RoutePattern = "^/([a-z0-9_-]+/)+\\z";

    /// <summary>Holds the most levels an internal category tree has: a top category and its leaves.</summary>
    public const int InternalLevels = 2;
}
