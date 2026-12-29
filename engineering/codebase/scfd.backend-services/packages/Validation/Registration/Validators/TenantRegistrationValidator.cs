using System.Text.RegularExpressions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Registration.Validators;

/// <summary>Validates the registration of a tenant.</summary>
internal sealed partial class TenantRegistrationValidator : AbstractValidator<TenantRegistration>
{
    /// <summary>Creates the validator.</summary>
    public TenantRegistrationValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(registration => registration.Slug)
            .NotEmpty()
            .MustFitTrimmed(RegistrationConstants.MaxSlugLength)
            .Must(slug => SlugRegex().IsMatch(TenantSlug.Normalize(slug)))
            .WithText(RegistrationErrorTexts.TenantSlugMalformed);

        RuleFor(registration => registration.Name)
            .MustBeName(RegistrationConstants.MaxNameLength);
    }

    [GeneratedRegex(RegistrationConstants.SlugPattern)]
    private static partial Regex SlugRegex();
}
