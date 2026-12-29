using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Models;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Validators;

/// <summary>Validates a marketplace setup request.</summary>
internal sealed class MarketplaceSetupRequestValidator : AbstractValidator<MarketplaceSetupRequest>
{
    /// <summary>Creates the validator.</summary>
    public MarketplaceSetupRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.ShouldRotateKey)
            .Must((request, rotates) => !rotates || !request.ShouldIssueKey)
            .WithText(MarketplaceErrorTexts.KeyActionConflict);
    }
}
