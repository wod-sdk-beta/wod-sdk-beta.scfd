using FluentValidation;
using Scfd.Application.Media.Commands;
using Scfd.Application.Media.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Scfd.Infrastructure.Media.Validators;

/// <summary>Validates the command that saves the image policy.</summary>
/// <seealso cref="ContentSourceImagePolicyUpdateValidator"/>
internal sealed class SaveContentSourceImagePolicyCommandValidator : AbstractValidator<SaveContentSourceImagePolicyCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="update">The rules of the selection.</param>
    public SaveContentSourceImagePolicyCommandValidator(FluentValidation.IValidator<ContentSourceImagePolicyUpdate> update)
    {
        this.RuleForPayload(command => command.Update, update);
    }
}
