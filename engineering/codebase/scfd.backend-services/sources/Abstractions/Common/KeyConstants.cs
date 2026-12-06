namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Common;

/// <summary>Holds the shape of a stored key that code declares.</summary>
/// <remarks>Not specific to sources: it moves to the SDK kernel later.</remarks>
public static class KeyConstants
{
    /// <summary>Holds the regular expression a key matches: lowercase snake_case.</summary>
    public const string Pattern = "^[a-z0-9]+(_[a-z0-9]+)*$";
}
