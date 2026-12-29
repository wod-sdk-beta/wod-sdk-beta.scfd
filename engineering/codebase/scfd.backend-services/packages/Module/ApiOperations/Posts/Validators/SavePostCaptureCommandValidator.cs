using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Validators;

/// <summary>Validates the command that saves a pushed capture, before its handler.</summary>
/// <remarks>A reader in this host stamps a capture with the host's own clock; a caller's clock is another one.</remarks>
internal sealed class SavePostCaptureCommandValidator : AbstractValidator<SavePostCaptureCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="request">The validator of the command's body.</param>
    /// <param name="clock">The store's clock.</param>
    public SavePostCaptureCommandValidator(FluentValidation.IValidator<SaveCaptureRequest> request, IUtcClock clock)
    {
        this.RuleForPayload(command => command.Request, request);

        RuleFor(command => command.Request.Capture.CapturedAtUtc)
            .Must((_, at, context) =>
            {
                context.MessageFormatter.AppendArgument("Minutes", (int)PostEvidenceRules.MaxClockLead.TotalMinutes);
                return !PostEvidenceRules.IsAhead(at, clock.UtcNow);
            })
            .WithText(PostErrorTexts.CapturedAtAhead)
            .OverridePropertyName($"{nameof(SaveCaptureRequest.Capture)}.{nameof(SaveCaptureRequest.Capture.CapturedAtUtc)}")
            .When(command => command.Request.Capture is not null);
    }
}
