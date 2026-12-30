using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Ranges;

namespace Be.Data.Abstractions.Tests.Unit;

/// <summary>Checks the default and the two independent range processing choices.</summary>
public sealed class UpsertRangeOptionsTests
{
    [Fact]
    public void Default_ShouldValidateAndWriteAtomically()
    {
        UpsertRangeOptions options = default;

        UpsertRangeOptions.Default.Should().Be(options);
        options.ValidationProcessingMethod.Should().Be(RangeProcessingMethod.Atomic);
        options.WriteProcessingMethod.Should().Be(RangeProcessingMethod.Atomic);
    }

    [Theory]
    [InlineData(RangeProcessingMethod.Atomic, RangeProcessingMethod.PerItem)]
    [InlineData(RangeProcessingMethod.PerItem, RangeProcessingMethod.Atomic)]
    [InlineData(RangeProcessingMethod.PerItem, RangeProcessingMethod.PerItem)]
    public void Options_ShouldExposeIndependentPoliciesThroughBothContracts(
        RangeProcessingMethod validation,
        RangeProcessingMethod write)
    {
        IRepositoryRangeWriteOptions options = new UpsertRangeOptions
        {
            ValidationProcessingMethod = validation,
            WriteProcessingMethod = write,
        };

        IRangeValidationOptions validationOptions = options;
        IRangeWriteOptions writeOptions = options;
        validationOptions.ValidationProcessingMethod.Should().Be(validation);
        writeOptions.WriteProcessingMethod.Should().Be(write);
    }
}
