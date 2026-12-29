using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

/// <summary>Holds the error texts of the pipeline settings the OLX adapter refuses.</summary>
internal static class OlxAdapterErrorTexts
{
    /// <summary>Holds the text for a start address that OLX's <c>robots.txt</c> disallows.</summary>
    internal static readonly ErrorText AddressDisallowed = ScfdErrorText.Of("pipelines.olx_address_disallowed",
        en: "OLX's robots.txt disallows this address (/*?*{fragment}); start from a category or search address without that filter.",
        ru: "robots.txt сайта OLX запрещает этот адрес (/*?*{fragment}); начните с адреса категории или поиска без этого фильтра.",
        uz: "OLX saytining robots.txt fayli bu manzilni taqiqlaydi (/*?*{fragment}); bunday filtrsiz turkum yoki qidiruv manzilidan boshlang.");
}
