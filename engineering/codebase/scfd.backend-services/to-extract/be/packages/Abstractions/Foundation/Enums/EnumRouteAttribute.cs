namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Declares the relative path of an enum member, such as a source category's listing page.</summary>
/// <remarks>Read the routes through <see cref="EnumRoutes{TEnum}"/>.</remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class EnumRouteAttribute : Attribute
{
    /// <summary>Initializes the route of a member.</summary>
    /// <param name="route">The member's relative path, such as <c>/elektronika/telefony/</c>.</param>
    public EnumRouteAttribute(string route)
    {
        Route = route;
    }

    /// <summary>Gets the member's relative path, as written.</summary>
    public string Route { get; }
}
