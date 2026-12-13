namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Declares the members of another enum a member maps from, such as provider codes.</summary>
/// <remarks>Read the map through <see cref="EnumMap{TSource, TTarget}"/>.</remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class MapsFromAttribute : Attribute
{
    /// <summary>Initializes the source members a target member maps from.</summary>
    /// <param name="sources">The members of the source enum the member maps from.</param>
    public MapsFromAttribute(params object[] sources)
    {
        Sources = [.. sources];
    }

    /// <summary>Gets the source members, as written: in order, duplicates kept.</summary>
    public IReadOnlyList<object> Sources { get; }
}
