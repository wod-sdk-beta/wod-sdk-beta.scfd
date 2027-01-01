using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Validators;

/// <summary>Validates the query that previews a selector, before its handler.</summary>
internal sealed class PreviewSubscriptionQueryValidator : AbstractValidator<PreviewSubscriptionQuery>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="request">The validator of the query's body.</param>
    public PreviewSubscriptionQueryValidator(FluentValidation.IValidator<SubscriptionPreviewRequest> request)
    {
        this.RuleForPayload(query => query.Request, request);
    }
}
