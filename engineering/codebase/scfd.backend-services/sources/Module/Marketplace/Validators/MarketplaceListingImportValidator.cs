using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using Limits = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace.MarketplaceListingImportConstants;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace.Validators;

/// <summary>Validates a listing submitted for import, before the rules of its marketplace.</summary>
internal sealed class MarketplaceListingImportValidator : AbstractValidator<MarketplaceListingImport>
{
    /// <summary>Creates the validator.</summary>
    public MarketplaceListingImportValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(listing => listing.ExternalId)
            .NotEmpty()
            .MustFitTrimmed(Limits.MaxExternalIdLength);

        RuleFor(listing => listing.Url)
            .MaximumLength(Limits.MaxUrlLength)
            .Must(MarketplaceAddresses.IsHttps)
            .WithText(MarketplaceErrorTexts.ListingUrlOffSite);

        RuleFor(listing => listing.Title)
            .NotEmpty()
            .MustFitTrimmed(Limits.MaxTitleLength);

        RuleFor(listing => listing.Description).MaximumLength(Limits.MaxDescriptionLength);
        RuleFor(listing => listing.PriceText).MaximumLength(Limits.MaxPriceTextLength);
        RuleFor(listing => listing.City).MaximumLength(Limits.MaxLabelLength);
        RuleFor(listing => listing.District).MaximumLength(Limits.MaxLabelLength);
        RuleFor(listing => listing.SellerName).MaximumLength(Limits.MaxLabelLength);

        RuleFor(listing => listing.ImageUrls)
            .MustHaveAtMost(Limits.MaxImages)
            .DependentRules(() => RuleForEach(listing => listing.ImageUrls)
                .Cascade(CascadeMode.Continue)
                .NotEmpty()
                .MaximumLength(Limits.MaxUrlLength)
                .Must(image => string.IsNullOrWhiteSpace(image) || MarketplaceAddresses.IsHttps(image))
                .WithText(MarketplaceErrorTexts.ImageUrlOffSite));

        RuleFor(listing => listing.Attributes)
            .MustHaveAtMost(Limits.MaxAttributes)
            .DependentRules(() => RuleForEach(listing => listing.Attributes)
                .Cascade(CascadeMode.Continue)
                .OverrideIndexer((_, _, attribute, _) => $"[{attribute.Key}]")
                .ChildRules(attribute =>
                {
                    attribute.RuleFor(pair => pair.Key)
                        .MaximumLength(Limits.MaxAttributeNameLength)
                        .OverridePropertyName(string.Empty);

                    attribute.RuleFor(pair => pair.Value)
                        .NotNull()
                        .MaximumLength(Limits.MaxAttributeValueLength)
                        .OverridePropertyName(string.Empty);
                }));
    }
}
