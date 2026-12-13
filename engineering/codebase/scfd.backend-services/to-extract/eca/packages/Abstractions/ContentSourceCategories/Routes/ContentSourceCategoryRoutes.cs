using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Routes;

/// <summary>Reads the route a source's external category declares.</summary>
public static class ContentSourceCategoryRoutes
{
    /// <summary>Gets the route a member declares through <see cref="EnumRoutes{TEnum}"/>.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <param name="external">The external member.</param>
    /// <returns>The member's route, as written.</returns>
    /// <exception cref="ArgumentException">The member declares no route.</exception>
    public static string RouteOf<TExternal>(TExternal external)
        where TExternal : struct, Enum =>
        EnumRoutes<TExternal>.RouteOf(external)
            ?? throw new ArgumentException($"{typeof(TExternal).Name}.{external} declares no route.", nameof(external));
}
