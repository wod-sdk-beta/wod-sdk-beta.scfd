using FluentValidation;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Validators;

/// <summary>Validates a content publisher row before it is written.</summary>
internal sealed class ContentPublisherValidator : AbstractValidator<ContentPublisherEntity>
{
    /// <summary>Creates the validator with the publisher's rules.</summary>
    public ContentPublisherValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(publisher => publisher.Id)
            .NotEmpty();

        RuleFor(publisher => publisher.Key.Value)
            .MustBeKey(OrganizationKey.MaxLength, OrganizationKey.Pattern);

        RuleFor(publisher => publisher.Name)
            .NotEmpty()
            .MaximumLength(ContentPublisherConstants.MaxNameLength)
            .MustBeStorableText();

        RuleFor(publisher => publisher.Description)
            .NotEmpty()
            .MaximumLength(ContentPublisherConstants.MaxDescriptionLength)
            .MustBeStorableText();

        RuleFor(publisher => publisher.LogoFileId)
            .NotEmpty();
    }
}
