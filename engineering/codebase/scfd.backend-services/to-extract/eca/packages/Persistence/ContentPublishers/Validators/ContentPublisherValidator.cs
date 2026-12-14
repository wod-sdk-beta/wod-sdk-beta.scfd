using FluentValidation;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.Validators;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPublishers.Validators;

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
            .MaximumLength(ContentPublisherConstants.MaxNameLength);

        RuleFor(publisher => publisher.Description)
            .NotEmpty()
            .MaximumLength(ContentPublisherConstants.MaxDescriptionLength);

        RuleFor(publisher => publisher.LogoFileId)
            .NotEmpty();
    }
}
