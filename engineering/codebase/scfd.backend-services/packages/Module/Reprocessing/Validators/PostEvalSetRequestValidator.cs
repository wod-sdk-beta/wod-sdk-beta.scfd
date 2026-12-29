using System.Text.RegularExpressions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing.Validators;

/// <summary>Validates a request to fill an eval set from stored posts.</summary>
internal sealed partial class PostEvalSetRequestValidator : AbstractValidator<PostEvalSetRequest>
{
    /// <summary>Creates the validator.</summary>
    public PostEvalSetRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.Set)
            .Must(set => set is not null && SetKey().IsMatch(set))
            .WithText(ReprocessingErrorTexts.SetKeyMalformed)
            .MaximumLength(PostReprocessingConstants.MaxSetKeyLength);

        RuleFor(request => request.UseCase)
            .Must((_, useCase, context) =>
            {
                context.MessageFormatter.AppendArgument("UseCases", string.Join(", ", PostReprocessingConstants.UseCases));
                return PostReprocessingConstants.UseCases.Contains(useCase);
            })
            .WithText(ReprocessingErrorTexts.UseCaseUnknown);

        RuleFor(request => request.Sample)
            .InclusiveBetween(1, PostReprocessingConstants.MaxSample)
            .WithText(ReprocessingErrorTexts.SampleOutOfRange);

        RuleFor(request => request.ContentSourceIds)
            .NotNull()
            .MustHaveAtMost(PostReprocessingConstants.MaxContentSources)
            .WithText(ReprocessingErrorTexts.TooManySources);

        RuleFor(request => request.Expected)
            .Must(expected => expected is PostReprocessingConstants.ExpectedEmpty or PostReprocessingConstants.ExpectedCurrent)
            .WithText(ReprocessingErrorTexts.ExpectedUnknown);

        // A null or blank field is dropped by the eval bench, so it passes here.
        RuleFor(request => request.ScoreFields)
            .NotNull()
            .MustHaveAtMost(PostReprocessingConstants.MaxScoreFields)
            .DependentRules(() => RuleForEach(request => request.ScoreFields)
                .Cascade(CascadeMode.Continue)
                .MaximumLength(PostReprocessingConstants.MaxScoreFieldLength)
                .MustBeStorableText());

        RuleFor(request => request.Note)
            .MustFitTrimmed(PostReprocessingConstants.MaxNoteLength)
            .MustBeStorableText();
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SetKey();
}
