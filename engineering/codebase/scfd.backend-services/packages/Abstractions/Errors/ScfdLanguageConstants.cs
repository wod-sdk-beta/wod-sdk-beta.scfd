namespace WoD.Sdk.Beta.Be.Scfd.Errors;

/// <summary>Holds the languages SCFD answers in.</summary>
public static class ScfdLanguageConstants
{
    /// <summary>Holds the language of the declared text itself, which any other language falls back to.</summary>
    public const string English = "en";

    /// <summary>Holds the Russian language.</summary>
    public const string Russian = "ru";

    /// <summary>Holds the Uzbek language, in Latin script.</summary>
    public const string Uzbek = "uz";

    /// <summary>Holds every language, the default one first.</summary>
    public static readonly IReadOnlyList<string> All = [English, Russian, Uzbek];

    /// <summary>Holds the languages an error text is translated to.</summary>
    public static readonly IReadOnlyList<string> Translated = [Russian, Uzbek];
}
