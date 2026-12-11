using FluentValidation;
using FluentValidation.Results;
using WoD.Sdk.Beta.Be.Eca.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Enums;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Extensions;
using WoD.Sdk.Beta.Be.Validation.Formats.Extensions;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Validators;

/// <summary>Validates a content source's declaration specification.</summary>
public sealed class ContentSourceSpecValidator : AbstractValidator<ContentSourceSpec>
{
    /// <summary>Initializes the rules for content source specifications.</summary>
    public ContentSourceSpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.Key)
            .MustBeAContentSourceKey();

        RuleFor(spec => spec.ContentPublisherKey)
            .MustBeAnOrganizationKey();

        RuleFor(spec => spec.Name)
            .NotEmpty()
            .MaximumLength(ContentSourceConstants.MaxNameLength)
            .MustBeTrimmed("Supply the content source name without leading or trailing whitespace.");

        RuleFor(spec => spec.Type)
            .IsInEnum();

        RuleFor(spec => spec.Url)
            .NotNull()
            .WithMessage("Supply the content source URL.")
            .MustBeHttpUrl()
            .WithMessage("Supply the content source URL as an absolute http or https address.")
            .MustHaveNoUserInfo()
            .WithMessage("Supply the content source URL without user information: credentials never belong in a stored address.")
            .MustNotUseIpLiteralHost()
            .When(spec => spec.Type == PostSourceType.Web, ApplyConditionTo.CurrentValidator)
            .WithMessage("Supply a web content source URL by its DNS host name, not an IP address.")
            .MustHaveNoFragment()
            .WithMessage("Supply the content source URL without a fragment.")
            .MustBeAbsoluteForm()
            .WithMessage("Supply the content source URL exactly as its absolute form: a lowercase scheme and host, a root path, no default port and no unescaped character.")
            .MustFitLength(ContentSourceConstants.MaxUrlLength)
            .WithMessage($"Supply the content source URL within {ContentSourceConstants.MaxUrlLength} characters.")
            .MustBeAPlatformAddress(spec => spec.Type)
            .WithMessage(spec => $"Supply a {spec.Type} content source as {PostSourceTypeConstants.AddressShapes[spec.Type].Describe()}, with no query, fragment or other segment.");

        RuleFor(spec => spec.ReadMethod)
            .IsInEnum()
            .Must((spec, readMethod) => !Enum.IsDefined(spec.Type) || PostSourceTypeConstants.AllowsReadMethod(spec.Type, readMethod))
            .WithMessage(spec => $"Supply a read method a {spec.Type} content source allows: {string.Join(", ", PostSourceTypeConstants.ReadMethods[spec.Type].Order())}.");
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<ContentSourceSpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a content source specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }
}
