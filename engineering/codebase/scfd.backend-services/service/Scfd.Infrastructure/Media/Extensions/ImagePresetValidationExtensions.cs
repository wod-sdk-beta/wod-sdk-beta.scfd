using FluentValidation;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Scfd.Infrastructure.Media.Extensions;

/// <summary>Validates the image presets a request names.</summary>
internal static class ImagePresetValidationExtensions
{
    /// <summary>Holds the most presets the image policy takes: one of each size.</summary>
    internal const int MaxPostPresets = 5;

    /// <summary>Refuses a preset the Files service does not offer; a null passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the preset.</param>
    internal static IRuleBuilderOptions<T, string?> MustBeImagePreset<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule
            .Must(preset => preset is null || ImageVariantPresets.TryGetWidth(preset, out _))
            .WithText(ImagePresetErrorTexts.PresetUnknown);
    }
}
