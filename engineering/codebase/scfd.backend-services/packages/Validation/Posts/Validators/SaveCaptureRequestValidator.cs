using FluentValidation;

namespace WoD.Sdk.Beta.Be.Scfd.Posts.Validators;

/// <summary>Validates a capture and its envelope as they are pushed.</summary>
/// <seealso cref="CaptureValidator"/>
/// <seealso cref="PostEnvelopeValidator"/>
internal sealed class SaveCaptureRequestValidator : AbstractValidator<SaveCaptureRequest>
{
    /// <summary>Creates the validator.</summary>
    public SaveCaptureRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.Capture)
            .NotNull()
            .SetValidator(new CaptureValidator());

        RuleFor(request => request.Envelope)
            .NotNull()
            .SetValidator(new PostEnvelopeValidator());
    }
}
