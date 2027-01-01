using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;
using WoD.Sdk.Beta.Be.Scfd.Registration.Validators;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Scfd.Tests.Unit.Registration;

/// <summary>Builds the registration validators as a host composes them.</summary>
internal static class RequestValidators
{
    internal static readonly IValidator<TenantRegistration> Tenant = Adapt(new TenantRegistrationValidator());

    internal static IValidator<ApiKeyIssue> ApiKeyIssue(DateTimeOffset now)
    {
        return Adapt(new ApiKeyIssueValidator(new UtcClock(new FakeTimeProvider(now))));
    }

    internal static IValidator<PipelineDeclaration> Declaration(DateTimeOffset now, params string[] processors)
    {
        return Adapt(new PipelineDeclarationValidator(new ModulePipelineCapabilities(processors.Contains, () => now)));
    }

    internal static IValidator<PipelineUpdate> Update(params string[] processors)
    {
        return Adapt(new PipelineUpdateValidator(new ModulePipelineCapabilities(processors.Contains, () => DateTimeOffset.UnixEpoch)));
    }

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
    }
}
