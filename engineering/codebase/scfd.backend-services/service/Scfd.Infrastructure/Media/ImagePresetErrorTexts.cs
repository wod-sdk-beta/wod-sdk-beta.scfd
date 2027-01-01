using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace Scfd.Infrastructure.Media;

/// <summary>Holds the error texts of the image presets.</summary>
internal static class ImagePresetErrorTexts
{
    /// <summary>Holds the text for a preset the Files service does not offer.</summary>
    internal static readonly ErrorText PresetUnknown = new("content_sources.image_preset_unknown",
        "Choose an image preset from s1 through s5.");
}
