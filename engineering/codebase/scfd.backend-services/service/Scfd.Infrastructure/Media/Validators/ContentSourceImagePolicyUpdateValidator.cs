using FluentValidation;
using Scfd.Application.Media.Models;
using Scfd.Infrastructure.Media.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace Scfd.Infrastructure.Media.Validators;

/// <summary>Validates the selection of post image presets.</summary>
internal sealed class ContentSourceImagePolicyUpdateValidator : AbstractValidator<ContentSourceImagePolicyUpdate>
{
    /// <summary>Creates the validator.</summary>
    public ContentSourceImagePolicyUpdateValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(update => update.PostPresets)
            .NotNull()
            .MustHaveAtMost(ImagePresetValidationExtensions.MaxPostPresets)
            .DependentRules(() => RuleForEach(update => update.PostPresets)
                .Cascade(CascadeMode.Continue)
                .NotNull()
                .MustBeImagePreset());
    }
}
