using FluentValidation;
using FluentValidation.Results;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Eca.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Validation.Formats.Extensions;

namespace WoD.Sdk.Beta.Be.Eca.ContentPublishers.Validators;

/// <summary>Validates a content publisher's declaration specification.</summary>
public sealed class ContentPublisherSpecValidator : AbstractValidator<ContentPublisherSpec>
{
    /// <summary>Initializes the rules for publisher specifications.</summary>
    public ContentPublisherSpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.Key)
            .MustBeAnOrganizationKey();

        RuleFor(spec => spec.Name)
            .NotEmpty()
            .MaximumLength(ContentPublisherConstants.MaxNameLength)
            .MustBeTrimmed("Supply the publisher name without leading or trailing whitespace.");

        RuleFor(spec => spec.Description)
            .NotEmpty()
            .MaximumLength(ContentPublisherConstants.MaxDescriptionLength)
            .MustBeTrimmed("Supply the publisher description without leading or trailing whitespace.");

        RuleFor(spec => spec.Logo)
            .NotNull()
            .ChildRules(logo =>
            {
                logo.RuleFor(file => file.Content.Length)
                    .InclusiveBetween(1, ContentPublisherConstants.MaxLogoSizeBytes)
                    .OverridePropertyName(nameof(FileContentSpec.Content))
                    .WithMessage("Supply between {From} and {To} bytes for the publisher logo.");

                logo.RuleFor(file => file.ContentType)
                    .Equal(ContentPublisherConstants.LogoContentType, StringComparer.Ordinal);
            });
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<ContentPublisherSpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a publisher specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }
}
