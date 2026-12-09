namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Constants;

/// <summary>Holds the limits and the forms every category key and route is bound by.</summary>
public static class CategoryConstants
{
    /// <summary>Holds the maximum allowed category key depth in path segments.</summary>
    public const int MaxDepth = 6;

    /// <summary>Holds the pattern for a category key: lowercase English kebab-case segments of
    /// <c>[a-z0-9]+(-[a-z0-9]+)*</c> separated by <c>/</c>.</summary>
    public const string KeyPattern = @"\A[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*\z";

    /// <summary>Holds the root a relative route resolves against, so a route reads as the same path whichever
    /// source it is bound to.</summary>
    public static readonly Uri RouteRoot = new("http://route.invalid/");
}
