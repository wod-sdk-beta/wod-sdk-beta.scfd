namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Declares the regular expression the routes of an enum's members follow.</summary>
/// <remarks>Read the pattern through <see cref="EnumRoutes{TEnum}.Pattern"/>.</remarks>
[AttributeUsage(AttributeTargets.Enum, AllowMultiple = false)]
public sealed class EnumRoutePatternAttribute : Attribute
{
    /// <summary>Initializes the route format of an enum.</summary>
    /// <param name="pattern">The regular expression a route follows, such as <c>^/([a-z0-9_-]+/)+$</c>.</param>
    public EnumRoutePatternAttribute(string pattern)
    {
        Pattern = pattern;
    }

    /// <summary>Gets the regular expression a route follows, as written.</summary>
    public string Pattern { get; }
}
