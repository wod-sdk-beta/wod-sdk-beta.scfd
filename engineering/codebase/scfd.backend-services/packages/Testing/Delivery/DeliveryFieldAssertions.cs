using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Checks the fields an error names, the same way for every form of the delivery broker.</summary>
internal static class DeliveryFieldAssertions
{
    /// <summary>Requires exactly these fields, each written as its path and code; a wire path differs in case alone.</summary>
    internal static void ShouldName(this AppError error, params string[] fields)
    {
        error.Should().BeAssignableTo<ValidationError>().Which
            .Failures.Select(failure => $"{failure.Property} {failure.Code}".ToLowerInvariant())
            .Should().Equal(fields.Select(field => field.ToLowerInvariant()));
    }
}
