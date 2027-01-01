using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Posts.Validators;

/// <summary>Validates the fields an extraction read from a capture.</summary>
/// <remarks>The free JSON of <c>extras</c> is bounded by the request's size only.</remarks>
internal sealed class PostEnvelopeValidator : AbstractValidator<PostEnvelope>
{
    private const string ListingExtra = "listing";

    /// <summary>Creates the validator.</summary>
    public PostEnvelopeValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(envelope => envelope.Schema)
            .MaximumLength(PostCaptureConstants.MaxTextLength);

        RuleFor(envelope => envelope.Title)
            .MaximumLength(PostCaptureConstants.MaxTextLength);

        RuleFor(envelope => envelope.Text)
            .MaximumLength(PostCaptureConstants.MaxTextLength);

        RuleFor(envelope => envelope.FormatType)
            .MaximumLength(PostCaptureConstants.MaxTextLength);

        RuleForPublisher();
        RuleForValues();
        RuleForDictionaries();
        RuleForStamp();
    }

    private void RuleForPublisher()
    {
        RuleFor(envelope => envelope.Author!).ChildRules(author =>
        {
            author.RuleFor(value => value.Name).MaximumLength(PostCaptureConstants.MaxTextLength);
            author.RuleFor(value => value.Handle).MaximumLength(PostCaptureConstants.MaxTextLength);
            author.RuleFor(value => value.Url).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        RuleFor(envelope => envelope.PostedAt!).ChildRules(posted =>
        {
            posted.RuleFor(value => value.Value).MaximumLength(PostCaptureConstants.MaxTextLength);
            posted.RuleFor(value => value.TimeZone).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        RuleFor(envelope => envelope.Language!).ChildRules(language =>
        {
            language.RuleFor(value => value.Code).MaximumLength(PostCaptureConstants.MaxLanguageLength);
            language.RuleFor(value => value.Script).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        RuleFor(envelope => envelope.Location!).ChildRules(location =>
            location.RuleForObjects(value => value.Mentions, mentions =>
                mentions.RuleFor(mention => mention.Text).MaximumLength(PostCaptureConstants.MaxTextLength)));
    }

    private void RuleForValues()
    {
        this.RuleForObjects(envelope => envelope.Media, media =>
        {
            media.RuleFor(item => item.Url).MaximumLength(PostCaptureConstants.MaxTextLength);
            media.RuleFor(item => item.FileRef).MaximumLength(PostCaptureConstants.MaxTextLength);
            media.RuleFor(item => item.Hash).MaximumLength(PostCaptureConstants.MaxTextLength);
            media.RuleFor(item => item.Role).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        this.RuleForObjects(envelope => envelope.Links, links =>
        {
            links.RuleFor(link => link.Url).MaximumLength(PostCaptureConstants.MaxTextLength);
            links.RuleFor(link => link.Text).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        this.RuleForObjects(envelope => envelope.Prices, prices =>
        {
            prices.RuleFor(price => price.Currency).MaximumLength(PostCaptureConstants.MaxTextLength);
            prices.RuleFor(price => price.Per).MaximumLength(PostCaptureConstants.MaxTextLength);
            prices.RuleFor(price => price.Raw).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        this.RuleForObjects(envelope => envelope.Dates, dates =>
        {
            dates.RuleFor(date => date.Value).MaximumLength(PostCaptureConstants.MaxTextLength);
            dates.RuleFor(date => date.End).MaximumLength(PostCaptureConstants.MaxTextLength);
            dates.RuleFor(date => date.Raw).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        this.RuleForObjects(envelope => envelope.Contacts, contacts =>
        {
            contacts.RuleFor(contact => contact.Value).MaximumLength(PostCaptureConstants.MaxTextLength);
            contacts.RuleFor(contact => contact.Raw).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        this.RuleForObjects(envelope => envelope.Tags, tags =>
        {
            tags.RuleFor(tag => tag.Tag).MaximumLength(PostCaptureConstants.MaxTextLength);
            tags.RuleFor(tag => tag.Version).MaximumLength(PostCaptureConstants.MaxTextLength);
        });

        this.RuleForTexts(envelope => envelope.SourceTags);
        this.RuleForTexts(envelope => envelope.Flags);
    }

    private void RuleForDictionaries()
    {
        RuleFor(envelope => envelope.Extras)
            .MustHaveAtMost(PostCaptureConstants.MaxItems)
            .DependentRules(() => RuleFor(envelope => envelope.Extras)
                .Must(extras => extras?.TryGetValue(ListingExtra, out var listing) != true
                    || !ListingProjection.HasCombinedOrNumericEnumValue(listing))
                .WithText(PostErrorTexts.ListingValueCombined)
                .OverridePropertyName($"{nameof(PostEnvelope.Extras)}[{ListingExtra}]"));

        RuleFor(envelope => envelope.FieldSources)
            .MustHaveAtMost(PostCaptureConstants.MaxItems)
            .DependentRules(() => RuleForEach(envelope => envelope.FieldSources)
                .Cascade(CascadeMode.Continue)
                .OverrideIndexer((_, _, source, _) => $"[{source.Key}]")
                .ChildRules(sources => sources.RuleFor(source => source.Value.Rule)
                    .MaximumLength(PostCaptureConstants.MaxTextLength)
                    .When(source => source.Value is not null)
                    .OverridePropertyName(nameof(FieldSource.Rule))));
    }

    private void RuleForStamp()
    {
        RuleFor(envelope => envelope.Extraction)
            .NotNull()
            .ChildRules(stamp =>
            {
                stamp.RuleFor(value => value.NormVersion).MaximumLength(PostCaptureConstants.MaxTextLength);
                stamp.RuleFor(value => value.RulesVersion).MaximumLength(PostCaptureConstants.MaxTextLength);
                stamp.RuleFor(value => value.TiersRun).MustHaveAtMost(PostCaptureConstants.MaxItems);
                stamp.RuleFor(value => value.Ai!).ChildRules(ai =>
                {
                    ai.RuleFor(value => value.Model).MaximumLength(PostCaptureConstants.MaxTextLength);
                    ai.RuleFor(value => value.PromptVersion).MaximumLength(PostCaptureConstants.MaxTextLength);
                });
            });
    }
}
