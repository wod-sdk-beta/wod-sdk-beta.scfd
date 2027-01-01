using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Commands;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Validators;

/// <summary>Validates the command that subscribes a tenant, before its handler.</summary>
internal sealed class SubscribeToPostsCommandValidator : AbstractValidator<SubscribeToPostsCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="declaration">The validator of the command's body.</param>
    public SubscribeToPostsCommandValidator(FluentValidation.IValidator<SubscriptionDeclaration> declaration)
    {
        this.RuleForPayload(command => command.Declaration, declaration);
    }
}
