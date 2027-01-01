using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Data.Ranges;

/// <summary>Holds the field errors the range validators share.</summary>
internal static class RangeFieldErrors
{
    /// <summary>The error of a position that holds no row.</summary>
    public static readonly FieldError MissingItem = new()
    {
        Property = string.Empty, Code = "MissingItem", Message = "Supply a row.",
    };

    /// <summary>The error of a row whose ID another row of the range holds.</summary>
    public static readonly FieldError DuplicateId = new()
    {
        Property = nameof(IEntityWithId<Guid>.Id), Code = "DuplicateId", Message = "Supply each row ID once.",
    };
}
