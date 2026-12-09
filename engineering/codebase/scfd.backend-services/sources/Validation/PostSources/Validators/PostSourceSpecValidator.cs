using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Extensions;
using WoW.Two.Sdk.Beta.Be.Validation.Formats.Extensions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;

/// <summary>Validates a post source's declaration specification.</summary>
public sealed class PostSourceSpecValidator : AbstractValidator<PostSourceSpec>
{
    /// <summary>Initializes the rules for post source specifications.</summary>
    public PostSourceSpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.Key)
            .MustBeAPostSourceKey();

        RuleFor(spec => spec.PostPublisherKey)
            .MustBeAPostPublisherKey();

        RuleFor(spec => spec.Name)
            .NotEmpty()
            .MaximumLength(PostSourceConstants.MaxNameLength)
            .MustBeTrimmed("Supply the post source name without leading or trailing whitespace.");

        RuleFor(spec => spec.Type)
            .IsInEnum();

        RuleFor(spec => spec.Url)
            .NotNull()
            .WithMessage("Supply the post source URL.")
            .MustBeHttpUrl()
            .WithMessage("Supply the post source URL as an absolute http or https address.")
            .MustHaveNoUserInfo()
            .WithMessage("Supply the post source URL without user information: credentials never belong in a stored address.")
            .MustNotUseIpLiteralHost()
            .When(spec => spec.Type == PostSourceType.Web, ApplyConditionTo.CurrentValidator)
            .WithMessage("Supply a web post source URL by its DNS host name, not an IP address.")
            .MustHaveNoFragment()
            .WithMessage("Supply the post source URL without a fragment.")
            .MustBeAbsoluteForm()
            .WithMessage("Supply the post source URL exactly as its absolute form: a lowercase scheme and host, a root path, no default port and no unescaped character.")
            .MustFitLength(PostSourceConstants.MaxUrlLength)
            .WithMessage($"Supply the post source URL within {PostSourceConstants.MaxUrlLength} characters.")
            .MustBeAPlatformAddress(spec => spec.Type)
            .WithMessage(spec => $"Supply a {spec.Type} post source as {PostSourceTypeConstants.AddressShapes[spec.Type].Describe()}, with no query, fragment or other segment.");

        RuleFor(spec => spec.ReadMethod)
            .IsInEnum()
            .Must((spec, readMethod) => !Enum.IsDefined(spec.Type) || PostSourceTypeConstants.AllowsReadMethod(spec.Type, readMethod))
            .WithMessage(spec => $"Supply a read method a {spec.Type} post source allows: {string.Join(", ", PostSourceTypeConstants.ReadMethods[spec.Type].Order())}.");
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<PostSourceSpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a post source specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }
}
