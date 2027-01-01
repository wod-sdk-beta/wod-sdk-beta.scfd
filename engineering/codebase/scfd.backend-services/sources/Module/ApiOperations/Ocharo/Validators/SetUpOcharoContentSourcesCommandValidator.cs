using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Commands;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Validators;

/// <summary>Validates the command that sets up Ocharo's sources.</summary>
/// <seealso cref="OcharoSetupRequestValidator"/>
internal sealed class SetUpOcharoContentSourcesCommandValidator : AbstractValidator<SetUpOcharoContentSourcesCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="request">The rules of the request.</param>
    public SetUpOcharoContentSourcesCommandValidator(FluentValidation.IValidator<OcharoSetupRequest> request)
    {
        this.RuleForPayload(command => command.Request, request);
    }
}
