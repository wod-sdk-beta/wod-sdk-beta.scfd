using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Validators;

/// <summary>Validates the command that records a pushed observation, before its handler.</summary>
internal sealed class ObservePostLinkCommandValidator : AbstractValidator<ObservePostLinkCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="request">The validator of the command's body.</param>
    public ObservePostLinkCommandValidator(FluentValidation.IValidator<LinkObservationRequest> request)
    {
        this.RuleForPayload(command => command.Request, request);
    }
}
