using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Ranges;

namespace Be.Data.Abstractions.Tests.Unit;

/// <summary>Checks which range policies a repository with an atomic write accepts.</summary>
public sealed class UpsertRangeOptionsExtensionsTests
{
    private const RangeProcessingMethod Undefined = (RangeProcessingMethod)42;

    [Theory]
    [InlineData(RangeProcessingMethod.Atomic)]
    [InlineData(RangeProcessingMethod.PerItem)]
    public void RequireAtomicWrite_ShouldAcceptEveryValidationPolicy(RangeProcessingMethod validation)
    {
        new UpsertRangeOptions { ValidationProcessingMethod = validation }.RequireAtomicWrite();
    }

    [Fact]
    public void RequireAtomicWrite_ShouldRefuseAPerItemWrite()
    {
        var options = new UpsertRangeOptions { WriteProcessingMethod = RangeProcessingMethod.PerItem };

        Assert.Throws<NotSupportedException>(() => options.RequireAtomicWrite());
    }

    [Theory]
    [InlineData(Undefined, RangeProcessingMethod.Atomic)]
    [InlineData(Undefined, RangeProcessingMethod.PerItem)]
    [InlineData(RangeProcessingMethod.Atomic, Undefined)]
    public void RequireAtomicWrite_ShouldRefuseAnUndefinedMethod(
        RangeProcessingMethod validation,
        RangeProcessingMethod write)
    {
        var options = new UpsertRangeOptions { ValidationProcessingMethod = validation, WriteProcessingMethod = write };

        Assert.Throws<ArgumentOutOfRangeException>("options", () => options.RequireAtomicWrite());
    }
}
