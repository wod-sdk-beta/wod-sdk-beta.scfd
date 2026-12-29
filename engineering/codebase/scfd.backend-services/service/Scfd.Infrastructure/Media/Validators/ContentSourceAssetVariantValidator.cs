using FluentValidation;
using Scfd.Application.Media.Models;
using Scfd.Infrastructure.Media.Extensions;

namespace Scfd.Infrastructure.Media.Validators;

/// <summary>Validates the size a caller asks of a stored image.</summary>
internal sealed class ContentSourceAssetVariantValidator : AbstractValidator<ContentSourceAssetVariant>
{
    /// <summary>Creates the validator.</summary>
    public ContentSourceAssetVariantValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(variant => variant.Preset).MustBeImagePreset();
    }
}
