namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Refers to a kind of contact point.</summary>
public enum ContactType
{
    /// <summary>A phone number, as <c>+998XXXXXXXXX</c>.</summary>
    Phone,

    /// <summary>A messenger or social handle.</summary>
    Handle,

    /// <summary>An email address.</summary>
    Email,

    /// <summary>A URL.</summary>
    Url,
}
