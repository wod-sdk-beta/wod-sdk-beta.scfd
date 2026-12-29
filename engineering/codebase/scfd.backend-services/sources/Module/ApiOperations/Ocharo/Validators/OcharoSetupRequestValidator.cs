using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Validators;

/// <summary>Validates an Ocharo setup request.</summary>
internal sealed class OcharoSetupRequestValidator : AbstractValidator<OcharoSetupRequest>
{
    /// <summary>Creates the validator.</summary>
    public OcharoSetupRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        var known = OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);

        When(request => request.ContentPublisherIds is not null, () =>
        {
            // A selection of distinct IDs from the registry is no longer than the registry.
            RuleFor(request => request.ContentPublisherIds!)
                .NotEmpty()
                .MustHaveAtMost(known.Count)
                .DependentRules(() =>
                {
                    RuleForEach(request => request.ContentPublisherIds!)
                        .Cascade(CascadeMode.Continue)
                        .NotNull()
                        .Must(id => id is null || known.Contains(id))
                        .WithText(OcharoErrorTexts.PublisherUnknown);

                    RuleFor(request => request.ContentPublisherIds!)
                        .Custom(ReportRepeats);
                });
        });

        RuleFor(request => request.ShouldResetSelector)
            .Must((request, resets) => !resets || request.ShouldSetSelector)
            .WithText(OcharoErrorTexts.SelectorResetWithoutSelector);
    }

    private static void ReportRepeats(IReadOnlyList<string> ids, ValidationContext<OcharoSetupRequest> context)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (index, id) in ids.Index())
            if (id is not null && !seen.Add(id))
                context.AddFailure($"{context.PropertyPath}[{index}]", OcharoErrorTexts.PublisherRepeated);
    }
}
