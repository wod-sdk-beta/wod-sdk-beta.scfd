using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Files.Content;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;
using FoundationValidation = WoW.Two.Sdk.Beta.Be.Foundation.Validation;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Validators;

/// <summary>Validates a post publisher's declaration specification.</summary>
public sealed class PostPublisherSpecValidator : AbstractValidator<PostPublisherSpec>
{
    /// <summary>Gets the default publisher specification validator.</summary>
    public static FoundationValidation.IValidator<PostPublisherSpec> Default { get; } =
        new FoundationValidation.FluentValidationAdapter<PostPublisherSpec>([new PostPublisherSpecValidator()]);

    /// <summary>Initializes the rules for publisher specifications.</summary>
    public PostPublisherSpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.Key)
            .NotEmpty()
            .MaximumLength(PostPublisherConstants.MaxKeyLength)
            .Must(IsTrimmed)
            .WithMessage("Supply the publisher key without leading or trailing whitespace.")
            .Matches(PostPublisherConstants.KeyPattern)
            .WithMessage("Supply the publisher key in lowercase snake_case.");

        RuleFor(spec => spec.Name)
            .NotEmpty()
            .MaximumLength(PostPublisherConstants.MaxNameLength)
            .Must(IsTrimmed)
            .WithMessage("Supply the publisher name without leading or trailing whitespace.");

        RuleFor(spec => spec.Description)
            .NotEmpty()
            .MaximumLength(PostPublisherConstants.MaxDescriptionLength)
            .Must(IsTrimmed)
            .WithMessage("Supply the publisher description without leading or trailing whitespace.");

        RuleFor(spec => spec.Logo)
            .NotNull()
            .ChildRules(logo =>
            {
                logo.RuleFor(file => file.Content.Length)
                    .InclusiveBetween(1, PostPublisherConstants.MaxLogoSizeBytes)
                    .OverridePropertyName(nameof(FileContentSpec.Content))
                    .WithMessage("Supply between {From} and {To} bytes for the publisher logo.");

                logo.RuleFor(file => file.ContentType)
                    .Equal(PostPublisherConstants.LogoContentType, StringComparer.Ordinal);
            });
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<PostPublisherSpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a publisher specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }

    private static bool IsTrimmed(string value) => value.AsSpan().Trim().Length == value.Length;
}
