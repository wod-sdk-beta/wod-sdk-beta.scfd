using System.Linq.Expressions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Posts.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Posts.Validators;

/// <summary>Validates a captured observation of a post.</summary>
/// <remarks>Judge a capture already cleaned of NUL characters: the store removes them, so no rule refuses one.</remarks>
internal sealed class CaptureValidator : AbstractValidator<Capture>
{
    /// <summary>Creates the validator.</summary>
    public CaptureValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(capture => capture.ExternalKey)
            .NotEmpty()
            .MaximumLength(PostCaptureConstants.MaxKeyLength);

        RuleForUrl(capture => capture.Url);
        RuleForUrl(capture => capture.RequestUrl);
        RuleForUrl(capture => capture.FinalUrl);

        RuleFor(capture => capture.RoleType)
            .IsInEnum();

        RuleFor(capture => capture.CapturedAtUtc)
            .Must(at => at.Offset == TimeSpan.Zero)
            .WithText(PostErrorTexts.CapturedAtNotUtc);

        RuleFor(capture => capture.ContentProjection)
            .NotNull()
            .MaximumLength(PostCaptureConstants.MaxTextLength);

        // The column is a smallint; a status beyond it would be stored as another one.
        RuleFor(capture => capture.HttpStatus)
            .InclusiveBetween((int)short.MinValue, short.MaxValue);

        RuleFor(capture => capture.ContentType)
            .MaximumLength(PostCaptureConstants.MaxTextLength);

        RuleFor(capture => capture.Locale)
            .MaximumLength(PostCaptureConstants.MaxTextLength);

        RuleFor(capture => capture.OriginKey)
            .MaximumLength(PostCaptureConstants.MaxKeyLength);

        RuleFor(capture => capture.Body.Length)
            .LessThanOrEqualTo(PostCaptureConstants.MaxBodyBytes)
            .OverridePropertyName(nameof(Capture.Body));

        RuleFor(capture => capture.Structured)
            .MustHaveAtMost(PostCaptureConstants.MaxItems);

        this.RuleForObjects(capture => capture.Media, media =>
        {
            media.RuleFor(item => item.Url).MaximumLength(PostCaptureConstants.MaxTextLength);
            media.RuleFor(item => item.ContentType).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        this.RuleForObjects(capture => capture.Links, links =>
        {
            links.RuleFor(link => link.Url).MaximumLength(PostCaptureConstants.MaxTextLength);
            links.RuleFor(link => link.Text).MaximumLength(PostCaptureConstants.MaxTextLength);
            links.RuleFor(link => link.Rel).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        // The store reads every warning, so the list itself must be there.
        RuleFor(capture => capture.Warnings)
            .NotNull();

        this.RuleForTexts(capture => capture.Warnings);
    }

    private void RuleForUrl(Expression<Func<Capture, string>> url)
    {
        RuleFor(url)
            .MaximumLength(PostCaptureConstants.MaxTextLength)
            .Must(IsWebUrl)
            .WithText(PostErrorTexts.UrlNotWeb);
    }

    private static bool IsWebUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && string.IsNullOrEmpty(uri.UserInfo);
    }
}
