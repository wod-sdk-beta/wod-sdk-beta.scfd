using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Posts.Validators;

/// <summary>Validates an operator's observation of a link as it is pushed.</summary>
/// <seealso cref="LinkObservationValidator"/>
internal sealed class LinkObservationRequestValidator : AbstractValidator<LinkObservationRequest>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="clock">The store's clock.</param>
    public LinkObservationRequestValidator(IUtcClock clock)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.Observation)
            .NotNull()
            .SetValidator(new LinkObservationValidator(clock));
    }
}
