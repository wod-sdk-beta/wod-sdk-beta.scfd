namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

/// <summary>Declares the route of an external category: the relative path of its listing page on the source's host.</summary>
/// <remarks>
/// - Goes on a member of a registry's external category enum, such as <c>OlxExternalCategoryType</c>; a member of an internal
///   enum must not carry it.
/// - <see cref="PostSourceCategories{TExternal, TInternal}"/> reads it once at construction; the registry's validator checks
///   that every member carries one and that each is a relative path no other member shares.
/// </remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class CategoryRouteAttribute : Attribute
{
    /// <summary>Initializes the route of an external category.</summary>
    /// <param name="route">The relative path of the category's page on the source's host, such as
    /// <c>/nedvizhimost/kvartiry/</c>.</param>
    public CategoryRouteAttribute(string route)
    {
        Route = route;
    }

    /// <summary>Gets the relative path of the category's page on the source's host, such as <c>/elektronika/</c>.</summary>
    public string Route { get; }
}
