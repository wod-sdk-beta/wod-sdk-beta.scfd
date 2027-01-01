using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing.Validators;

/// <summary>Validates a request to re-run post processing.</summary>
internal sealed class PostRerunRequestValidator : AbstractValidator<PostRerunRequest>
{
    /// <summary>Creates the validator.</summary>
    public PostRerunRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        // The rule reads three members and names the first of them.
        RuleFor(request => request)
            .Must(request => ScopesOf(request) == 1)
            .WithText(ReprocessingErrorTexts.ScopeAmbiguous)
            .OverridePropertyName(nameof(PostRerunRequest.PostIds));

        RuleFor(request => request.PostIds)
            .NotNull()
            .MustHaveAtMost(PostReprocessingConstants.MaxPosts)
            .WithText(ReprocessingErrorTexts.TooManyPosts);

        RuleFor(request => request.ContentSourceIds)
            .NotNull()
            .MustHaveAtMost(PostReprocessingConstants.MaxContentSources)
            .WithText(ReprocessingErrorTexts.TooManySources);

        RuleFor(request => request.UseCases)
            .NotNull()
            .MustHaveAtMost(PostReprocessingConstants.MaxUseCases)
            .DependentRules(() => RuleForEach(request => request.UseCases)
                .Cascade(CascadeMode.Continue)
                .NotNull()
                .Must((_, useCase, context) =>
                {
                    context.MessageFormatter.AppendArgument("UseCases", string.Join(", ", PostReprocessingConstants.UseCases));
                    return useCase is null || PostReprocessingConstants.UseCases.Contains(useCase);
                })
                .WithText(ReprocessingErrorTexts.UseCasesUnknown));

        RuleFor(request => request.PromptBefore)
            .GreaterThan(0)
            .WithText(ReprocessingErrorTexts.PromptVersionNotPositive);

        RuleFor(request => request.RequestedBy)
            .MustFitTrimmed(PostReprocessingConstants.MaxRequestedByLength)
            .MustBeStorableText();
    }

    private static int ScopesOf(PostRerunRequest request)
    {
        return (request.PostIds?.Count > 0 ? 1 : 0)
            + (request.ContentSourceIds?.Count > 0 ? 1 : 0) + (request.ShouldIncludeAllContentSources ? 1 : 0);
    }
}
