namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Refers to how much an attention item weighs; the more severe sorts first.</summary>
public enum ContentSourceAttentionSeverityLevel
{
    /// <summary>The operator should look when convenient.</summary>
    Warning,

    /// <summary>Collection is failing or refused.</summary>
    Danger,
}
