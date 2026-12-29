using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Models;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Validators;

/// <summary>Validates the page a caller asks for of a section's discoveries.</summary>
internal sealed class PipelineDiscoveryPageValidator : AbstractValidator<PipelineDiscoveryPage>
{
    private const int MaxLimit = 200;

    /// <summary>Creates the validator.</summary>
    public PipelineDiscoveryPageValidator()
    {
        RuleFor(page => page.Status)
            .Must(status => status is null or "pending" or "captured" or "failed" or "gone")
            .WithText(PipelineErrorTexts.DiscoveryStatusUnknown);

        RuleFor(page => page.Limit)
            .InclusiveBetween(1, MaxLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
