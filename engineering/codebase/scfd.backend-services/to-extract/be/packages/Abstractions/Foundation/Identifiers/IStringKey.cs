namespace WoD.Sdk.Beta.Be.Foundation.Identifiers;

/// <summary>Defines a typed key over a string: its text, pattern, longest length and how to build one.</summary>
/// <remarks>Implement it as a <c>readonly record struct</c>; judge its text with <see cref="StringKeys"/>.</remarks>
/// <typeparam name="TSelf">The key type itself.</typeparam>
public interface IStringKey<TSelf> where TSelf : IStringKey<TSelf>
{
    /// <summary>Gets the regular expression the text of every valid key matches.</summary>
    static abstract string Pattern { get; }

    /// <summary>Gets the longest allowed text length.</summary>
    static abstract int MaxLength { get; }

    /// <summary>Gets the key's text.</summary>
    string Value { get; }

    /// <summary>Builds a key from a text, checking none of it.</summary>
    /// <param name="value">The key's text.</param>
    /// <returns>The key holding <paramref name="value"/>.</returns>
    static abstract TSelf Create(string value);
}
