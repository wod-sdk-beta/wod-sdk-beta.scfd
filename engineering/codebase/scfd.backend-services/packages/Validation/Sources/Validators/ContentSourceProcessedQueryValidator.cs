using FluentValidation;
using WoD.Sdk.Beta.Be.Scfd.Sources.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Validators;

/// <summary>Validates a query of a source's processed posts.</summary>
internal sealed class ContentSourceProcessedQueryValidator : AbstractValidator<ContentSourceProcessedQuery>
{
    /// <summary>Creates the validator.</summary>
    public ContentSourceProcessedQueryValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        this.RuleForSourceQuery(query => query.Search, query => query.Filters, query => query.SortType, query => query.Limit,
            query => query.Cursor);
    }
}
