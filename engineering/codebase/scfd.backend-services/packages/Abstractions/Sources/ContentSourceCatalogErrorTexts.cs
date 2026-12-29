using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the error texts of the source catalog.</summary>
public static class ContentSourceCatalogErrorTexts
{
    /// <summary>Holds the text for an unknown catalog entry.</summary>
    public static readonly ErrorText EntryNotFound = ScfdErrorText.Of("content_source_catalog.entry_not_found",
        en: "No catalog entry has the key '{key}'.",
        ru: "В каталоге нет записи с ключом «{key}».",
        uz: "Katalogda «{key}» kalitli yozuv yo'q.");

    /// <summary>Holds the text for work refused because the source is turned off.</summary>
    public static readonly ErrorText TurnedOff = ScfdErrorText.Of("content_sources.turned_off",
        en: $"{ContentSourceCatalogConstants.TurnedOffReason}: The source is turned off on this instance.",
        ru: "Источник выключен на этом сервере.",
        uz: "Manba bu serverda o'chirilgan.");
}
