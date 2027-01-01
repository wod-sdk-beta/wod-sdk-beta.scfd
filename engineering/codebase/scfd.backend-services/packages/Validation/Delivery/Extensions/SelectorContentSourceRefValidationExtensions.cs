using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

/// <summary>Validates what every source ref of a selector holds, included or excluded.</summary>
internal static class SelectorContentSourceRefValidationExtensions
{
    /// <summary>Requires a ref to name exactly one of a content publisher, a content source and a pipeline.</summary>
    /// <param name="validator">The validator of the ref.</param>
    internal static void RuleForOneTarget(this AbstractValidator<SelectorContentSourceRef> validator)
    {
        validator
            .RuleFor(reference => reference)
            .Must(reference => HasOneTarget(reference))
            .WithText(SelectorErrorTexts.RefTargetCount)
            .OverridePropertyName(string.Empty);
    }

    /// <summary>Whether a ref names exactly one target.</summary>
    /// <param name="reference">The ref.</param>
    internal static bool HasOneTarget(SelectorContentSourceRef reference)
    {
        return (reference.ContentPublisherId.HasValue ? 1 : 0)
            + (reference.ContentSourceId.HasValue ? 1 : 0) + (reference.PipelineId.HasValue ? 1 : 0) == 1;
    }
}
