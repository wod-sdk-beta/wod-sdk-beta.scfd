namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

/// <summary>Declares the route of an external category: its listing page's path on the source's host.</summary>
/// <remarks>Goes on a member of a registry's external category enum, never on an internal one.</remarks>
[AttributeUsage(AttributeTargets.Field)]
public sealed class PostSourceCategoryRouteAttribute : Attribute
{
    /// <summary>Initializes the route of an external category.</summary>
    /// <param name="route">The relative path of the category's page on the source's host.</param>
    public PostSourceCategoryRouteAttribute(string route)
    {
        Route = route;
    }

    /// <summary>Gets the category's relative path on the source's host, such as <c>/elektronika/</c>.</summary>
    public string Route { get; }
}
