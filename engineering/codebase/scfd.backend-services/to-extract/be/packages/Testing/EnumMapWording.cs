namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Holds the words a mapped enum pair's failure messages name its two sides and their members by.</summary>
/// <param name="Source">The source side, such as <c>external</c>.</param>
/// <param name="Target">The target side, such as <c>internal</c>.</param>
/// <param name="Member">A member of either side, such as <c>category</c>.</param>
public sealed record EnumMapWording(
    string Source,
    string Target,
    string Member)
{
    /// <summary>Gets the plain wording: source, target and member.</summary>
    public static EnumMapWording Default { get; } = new("source", "target", "member");
}
