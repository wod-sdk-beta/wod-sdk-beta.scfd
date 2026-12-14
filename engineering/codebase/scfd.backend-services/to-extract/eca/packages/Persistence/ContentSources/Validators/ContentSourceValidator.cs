using FluentValidation;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.Validators;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Validators;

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
            .MaximumLength(ContentSourceConstants.MaxNameLength);

        RuleFor(source => source.PlatformInstanceType)
            .IsInEnum();

        RuleFor(source => source.Url)
            .NotNull()
            .Must(url => url.IsAbsoluteUri && url.AbsoluteUri.Length <= ContentSourceConstants.MaxUrlLength)
            .WithMessage($"'Url' must be an absolute address of at most {ContentSourceConstants.MaxUrlLength} characters.");

        RuleFor(source => source.ReadMethod)
            .IsInEnum();
    }
}
