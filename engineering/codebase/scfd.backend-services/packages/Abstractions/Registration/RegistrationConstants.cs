namespace WoW.Two.Sdk.Beta.Be.Scfd.Registration;

/// <summary>Holds the limits shared by every registration request.</summary>
public static class RegistrationConstants
{
    /// <summary>Holds the longest allowed tenant slug length.</summary>
    public const int MaxSlugLength = 63;

    /// <summary>Holds the longest allowed display name length.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Holds the retention class a source gets unless it states one.</summary>
    public const string StandardRetentionClass = "standard";
}
