using FluentValidation;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;

internal sealed class PostSearchStartQueryValidator : AbstractValidator<PostSearchStartQuery>
{
    public PostSearchStartQueryValidator()
    {
        RuleFor(query => query.HasRepeatedDateFields)
            .Equal(false)
            .OverridePropertyName("dateFilter")
            .WithMessage("Send one date filter with one value per field.");
    }
}
