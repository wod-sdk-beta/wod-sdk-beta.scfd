using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace Scfd.Infrastructure.Media;

/// <summary>Holds the error texts of the image presets.</summary>
internal static class ImagePresetErrorTexts
{
    /// <summary>Holds the text for a preset the Files service does not offer.</summary>
    internal static readonly ErrorText PresetUnknown = ScfdErrorText.Of("content_sources.image_preset_unknown",
        en: "Choose an image preset from s1 through s5.",
        ru: "Выберите размер изображения от s1 до s5.",
        uz: "s1 dan s5 gacha rasm o'lchamini tanlang.");
}
