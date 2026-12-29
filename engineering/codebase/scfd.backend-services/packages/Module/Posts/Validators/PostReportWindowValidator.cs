using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts.Validators;

/// <summary>Validates the window a report of an AI pass is asked for.</summary>
internal sealed class PostReportWindowValidator : AbstractValidator<PostReportWindow>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="clock">The store's clock.</param>
    public PostReportWindowValidator(IUtcClock clock)
    {
        RuleFor(window => window.SinceUtc)
            .Must(since => since is null || since < clock.UtcNow)
            .WithText(PostPassErrorTexts.ReportStartsLate);
    }
}
