namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Sources.Enums;

/// <summary>Defines whom a host's content sources serve.</summary>
public enum ContentSourceAudienceType
{
    /// <summary>The host composes the named sources, their provider settings and the operator routes.</summary>
    Internal,

    /// <summary>The host composes the generic engine and API alone.</summary>
    Public,
}
