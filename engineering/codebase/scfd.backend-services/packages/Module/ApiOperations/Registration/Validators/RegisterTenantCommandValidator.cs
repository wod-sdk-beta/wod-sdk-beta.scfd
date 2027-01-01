using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Validators;

/// <summary>Validates the command that registers a tenant, before its handler.</summary>
internal sealed class RegisterTenantCommandValidator : AbstractValidator<RegisterTenantCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="registration">The validator of the command's body.</param>
    public RegisterTenantCommandValidator(FluentValidation.IValidator<TenantRegistration> registration)
    {
        this.RuleForPayload(command => command.Registration, registration);
    }
}
