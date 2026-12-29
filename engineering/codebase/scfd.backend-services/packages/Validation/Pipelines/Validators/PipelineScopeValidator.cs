using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;

/// <summary>Validates the part of a source a pipeline collects.</summary>
internal sealed class PipelineScopeValidator : AbstractValidator<PipelineScope>
{
    /// <summary>Creates the validator.</summary>
    public PipelineScopeValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(scope => scope.Url)
            .Must((scope, url) => !scope.IsRestrictedToPath || !string.IsNullOrWhiteSpace(url))
            .WithText(PipelineErrorTexts.ScopeUrlMissing)
            .Must(url => string.IsNullOrWhiteSpace(url) || PipelineScopes.NormalizeUrl(url.Trim()) is not null)
            .WithText(PipelineErrorTexts.ScopeUrlMalformed)
            .MustBeStorableText();

        RuleForEach(scope => scope.Parameters)
            .Cascade(CascadeMode.Continue)
            .OverrideIndexer((_, _, parameter, _) => $"[{parameter.Key}]")
            .Must(parameter => !string.IsNullOrWhiteSpace(parameter.Key))
            .WithText(PipelineErrorTexts.ScopeParameterUnnamed)
            .Must(parameter => parameter.Key.Trim() != PipelineScopes.UrlName)
            .WithText(PipelineErrorTexts.ScopeParameterReserved)
            .Must((scope, parameter, context) =>
            {
                var name = parameter.Key.Trim();
                context.MessageFormatter.AppendArgument("Parameter", name);
                // Only a name with outer spaces can repeat one, and it is the one the caller corrects.
                return name.Length == 0 || name.Length == parameter.Key.Length || !scope.Parameters.Keys.Any(other => other != parameter.Key && other.Trim() == name);
            })
            .WithText(PipelineErrorTexts.ScopeParameterRepeated)
            .MustBeStorableText(parameter => [parameter.Key, parameter.Value]);

        RuleFor(scope => scope)
            .Must((_, scope, context) =>
            {
                context.MessageFormatter.AppendArgument("MaxLength", PipelineConstants.MaxScopeKeyLength);
                return PipelineScopes.KeyOf(scope) is not { Length: > PipelineConstants.MaxScopeKeyLength };
            })
            .WithText(PipelineErrorTexts.ScopeTooLong)
            .OverridePropertyName(string.Empty);
    }
}
