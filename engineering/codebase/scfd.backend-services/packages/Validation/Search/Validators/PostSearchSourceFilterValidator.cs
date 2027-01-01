using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Search.Validators;

/// <summary>Validates the sources and publishers a new search includes and excludes.</summary>
internal sealed class PostSearchSourceFilterValidator : AbstractValidator<PostSearchSourceFilter>
{
    /// <summary>Creates the validator.</summary>
    public PostSearchSourceFilterValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(filter => filter.IncludeContentSourceIds)
            .Must(HoldsIds)
            .WithText(PostSearchErrorTexts.FilterIdsInvalid);

        RuleFor(filter => filter.ExcludeContentSourceIds)
            .Must(HoldsIds)
            .WithText(PostSearchErrorTexts.FilterIdsInvalid)
            .Must((filter, excluded) => !IsOverlapping(filter.IncludeContentSourceIds, excluded))
            .WithText(PostSearchErrorTexts.FilterContradicts);

        RuleFor(filter => filter.IncludeContentPublisherIds)
            .Must(HoldsIds)
            .WithText(PostSearchErrorTexts.FilterIdsInvalid);

        RuleFor(filter => filter.ExcludeContentPublisherIds)
            .Must(HoldsIds)
            .WithText(PostSearchErrorTexts.FilterIdsInvalid)
            .Must((filter, excluded) => !IsOverlapping(filter.IncludeContentPublisherIds, excluded))
            .WithText(PostSearchErrorTexts.FilterContradicts);
    }

    private static bool HoldsIds(IReadOnlyList<Guid>? ids)
    {
        return ids is not null && !ids.Contains(Guid.Empty);
    }

    private static bool IsOverlapping(IReadOnlyList<Guid>? included, IReadOnlyList<Guid> excluded)
    {
        return included?.Intersect(excluded).Any() == true;
    }
}
