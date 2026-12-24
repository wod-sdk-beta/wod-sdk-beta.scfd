using FluentValidation;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.ReadMethods;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Validators;

/// <summary>Validates a content source row before it is written.</summary>
internal sealed class ContentSourceValidator : AbstractValidator<ContentSourceEntity>
{
    /// <summary>Creates the validator with the source's rules.</summary>
    public ContentSourceValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(source => source.Id)
            .NotEmpty();

        RuleFor(source => source.Key.Value)
            .MustBeKey(ContentSourceKey.MaxLength, ContentSourceKey.Pattern);

        RuleFor(source => source.ContentPublisherId)
            .NotEmpty();

        RuleFor(source => source.ContentPublisherKey.Value)
            .MustBeKey(OrganizationKey.MaxLength, OrganizationKey.Pattern);

        RuleFor(source => source.Name)
            .NotEmpty()
            .MaximumLength(ContentSourceConstants.MaxNameLength)
            .MustBeStorableText();

        RuleFor(source => source.PlatformInstanceType)
            .IsInEnum();

        RuleFor(source => source.Url)
            .NotNull()
            .Must(url => url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
                && url.Host.Length > 0 && url.UserInfo.Length == 0 && !url.AbsoluteUri.Contains('#')
                && url.AbsoluteUri.Length <= ContentSourceConstants.MaxUrlLength)
            .WithMessage($"Supply an HTTP or HTTPS address without credentials or a fragment, up to {ContentSourceConstants.MaxUrlLength} characters.");

        RuleFor(source => source.ReadMethod)
            .IsInEnum()
            .Must((source, method) => !Enum.IsDefined(source.PlatformInstanceType) || PlatformReadMethods.Of(source.PlatformInstanceType).Contains(method))
            .WithMessage("Supply a read method the platform supports.");
    }
}
