using FluentValidation;
using WoD.Sdk.Beta.Be.Scfd.Sources.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Validators;

/// <summary>Validates a query of a source's posts.</summary>
internal sealed class ContentSourcePostQueryValidator : AbstractValidator<ContentSourcePostQuery>
{
    /// <summary>Creates the validator.</summary>
    public ContentSourcePostQueryValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        this.RuleForSourceQuery(query => query.Search, query => query.Filters, query => query.SortType, query => query.Limit,
            query => query.Cursor);
    }
}
