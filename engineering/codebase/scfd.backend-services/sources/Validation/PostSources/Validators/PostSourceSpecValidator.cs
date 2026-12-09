using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;

/// <summary>Validates a post source's declaration specification.</summary>
public sealed class PostSourceSpecValidator : AbstractValidator<PostSourceSpec>
{
    /// <summary>Initializes the rules for source specifications.</summary>
    public PostSourceSpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.Key)
            .MustBeAPostSourceKey();

        RuleFor(spec => spec.PostPublisherKey)
            .NotEmpty()
            .MaximumLength(PostPublisherConstants.MaxKeyLength)
            .Matches(PostPublisherConstants.KeyPattern)
            .WithMessage("Supply the publisher key in lowercase snake_case.");

        RuleFor(spec => spec.Name)
            .NotEmpty()
            .MaximumLength(PostSourceSpecConstants.MaxNameLength)
            .MustBeTrimmed("Supply the source name without leading or trailing whitespace.");

        RuleFor(spec => spec.Type)
            .IsInEnum();

        RuleFor(spec => spec.Url)
            .NotNull()
            .WithMessage("Supply the source URL.")
            .Must(IsHttpUrl)
            .WithMessage("Supply the source URL as an absolute http or https address.")
            .Must(IsWithinMaxUrlLength)
            .WithMessage($"Supply the source URL within {PostSourceSpecConstants.MaxUrlLength} characters.");

        RuleFor(spec => spec.ReadMethod)
            .IsInEnum();
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<PostSourceSpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a source specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }

    private static bool IsHttpUrl(Uri url) =>
        url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);

    private static bool IsWithinMaxUrlLength(Uri url) =>
        url.OriginalString.Length <= PostSourceSpecConstants.MaxUrlLength;
}
