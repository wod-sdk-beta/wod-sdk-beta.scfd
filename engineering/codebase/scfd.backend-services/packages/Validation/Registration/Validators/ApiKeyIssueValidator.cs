using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Registration.Validators;

/// <summary>Validates the request for a tenant's API key.</summary>
internal sealed class ApiKeyIssueValidator : AbstractValidator<ApiKeyIssue>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="clock">The clock the expiry is compared with.</param>
    public ApiKeyIssueValidator(IUtcClock clock)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(issue => issue.Name)
            .MustBeName(ApiKeyConstants.MaxNameLength);

        RuleFor(issue => issue.Scopes)
            .NotEmpty()
            .WithText(RegistrationErrorTexts.ApiKeyScopesMissing)
            .MustHaveAtMost(RegistrationConstants.MaxApiKeyScopes)
            .DependentRules(() => RuleForEach(issue => issue.Scopes)
                .Cascade(CascadeMode.Continue)
                .Must((_, scope, context) =>
                {
                    context.MessageFormatter.AppendArgument("Scope", scope);
                    return !ScfdScopeConstants.OperatorScopes.Contains(scope);
                })
                .WithText(RegistrationErrorTexts.ApiKeyScopeOperator)
                .Must((_, scope, context) =>
                {
                    context.MessageFormatter.AppendArgument("Scope", scope);
                    return ScfdScopeConstants.TenantScopes.Contains(scope) || ScfdScopeConstants.OperatorScopes.Contains(scope);
                })
                .WithText(RegistrationErrorTexts.ApiKeyScopeUnknown));

        RuleFor(issue => issue.ExpiresAtUtc)
            .Must(expires => expires is null || expires > clock.UtcNow)
            .WithText(RegistrationErrorTexts.ApiKeyExpiryPassed);
    }
}
