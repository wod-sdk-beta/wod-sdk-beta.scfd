using FluentValidation;

namespace WoD.Sdk.Beta.Be.Scfd.Search.Validators;

/// <summary>Validates the category and advertised terms of a listing search.</summary>
internal sealed class RealEstateSearchFilterValidator : AbstractValidator<RealEstateSearchFilter>
{
    /// <summary>Creates the validator.</summary>
    public RealEstateSearchFilterValidator()
    {
        RuleFor(filter => filter.Type)
            .IsInEnum();

        RuleFor(filter => filter.TransactionType)
            .IsInEnum();

        RuleFor(filter => filter.PropertyUseType)
            .IsInEnum();
    }
}
