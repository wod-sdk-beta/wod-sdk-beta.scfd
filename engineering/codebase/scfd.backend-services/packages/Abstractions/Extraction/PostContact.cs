namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents a contact point published in a post.</summary>
public sealed record PostContact
{
    /// <summary>Gets the kind of contact point.</summary>
    public required ContactType Type { get; init; }

    /// <summary>Gets the contact value.</summary>
    /// <remarks>The value is normalized plain text.</remarks>
    public required string Value { get; init; }

    /// <summary>Gets the text it was read from.</summary>
    public string? Raw { get; init; }
}
