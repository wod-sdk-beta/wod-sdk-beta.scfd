using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Posts.Validators;

/// <summary>Validates evidence about a known link.</summary>
internal sealed class LinkObservationValidator : AbstractValidator<LinkObservation>
{
    /// <summary>The reasons the store takes, as its check constraint lists them.</summary>
    private static readonly HashSet<string> Reasons = new(StringComparer.Ordinal)
    {
        "direct_410", "direct_404", "named_redirect", "soft_404", "node_vanished", "absent_from_enumeration", "embed_not_found",
        "mtproto_empty", "delete_update", "provider_error_item", "compliance_delete", "api_missing", "seen_again", "manual",
    };

    /// <summary>Creates the validator.</summary>
    /// <param name="clock">The store's clock, which bounds how far ahead evidence may be dated.</param>
    public LinkObservationValidator(IUtcClock clock)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(observation => observation.ExternalKey)
            .NotEmpty()
            .MaximumLength(PostCaptureConstants.MaxKeyLength);

        RuleFor(observation => observation.Reason)
            .Must(reason => reason is not null && Reasons.Contains(reason))
            .WithText(PostErrorTexts.ObservationReasonUnsupported);

        RuleFor(observation => observation.SignalType)
            .IsInEnum();

        // The column is a smallint; a status beyond it would be stored as another one.
        RuleFor(observation => observation.HttpStatus)
            .InclusiveBetween((int)short.MinValue, short.MaxValue);

        RuleFor(observation => observation.ObservedAtUtc)
            .Must(at => at is null || at.Value.Offset == TimeSpan.Zero)
            .WithText(PostErrorTexts.ObservedAtNotUtc)
            .Must((_, at, context) =>
            {
                context.MessageFormatter.AppendArgument("Minutes", (int)PostEvidenceRules.MaxClockLead.TotalMinutes);
                return !PostEvidenceRules.IsAhead(at, clock.UtcNow);
            })
            .WithText(PostErrorTexts.ObservedAtAhead);
    }
}
