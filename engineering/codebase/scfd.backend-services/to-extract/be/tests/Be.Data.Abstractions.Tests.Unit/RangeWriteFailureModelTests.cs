using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Be.Data.Abstractions.Tests.Unit;

/// <summary>Checks how a range failure records the stage, original position and original error.</summary>
public sealed class RangeWriteFailureModelTests
{
    [Fact]
    public void Write_ShouldPreserveTheErrorWithoutAnIndex_WhenNoInputIsProven()
    {
        var error = AppErrorFactory.Conflict();

        var failure = RangeWriteFailureModel.Write(error);

        failure.Should().BeOfType<RangeWriteFailureModel>();
        failure.Type.Should().Be(RangeWriteFailureType.Write);
        failure.Error.Should().BeSameAs(error);
        typeof(RangeWriteFailureModel).GetProperty(nameof(IndexedRangeWriteFailureModel.InputIndex)).Should().BeNull();
    }

    [Fact]
    public void Write_ShouldKeepAFieldErrorAtTheWriteStage_WhenTheDatabaseDetectsADuplicate()
    {
        var error = ValidationError.From(
            [new FieldError { Property = "Name", Code = "Duplicate", Message = "In use." }]);

        IndexedRangeWriteFailureModel failure = RangeWriteFailureModel.Write(error, inputIndex: 0);

        failure.Type.Should().Be(RangeWriteFailureType.Write);
        failure.InputIndex.Should().Be(0);
        failure.Error.Should().BeSameAs(error);
    }

    [Fact]
    public void Validation_ShouldAcceptTheFirstInput()
    {
        var error = AppErrorFactory.Conflict();

        IndexedRangeWriteFailureModel failure = RangeWriteFailureModel.Validation(0, error);

        failure.Type.Should().Be(RangeWriteFailureType.Validation);
        failure.InputIndex.Should().Be(0);
        failure.Error.Should().BeSameAs(error);
    }

    [Fact]
    public void Factories_ShouldRejectNegativeIndices()
    {
        var error = AppErrorFactory.Conflict();
        Action validation = () => RangeWriteFailureModel.Validation(-1, error);
        Action write = () => RangeWriteFailureModel.Write(error, -1);

        validation.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("inputIndex");
        write.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("inputIndex");
    }

    [Fact]
    public void Factories_ShouldRejectMissingErrors()
    {
        Action validation = () => RangeWriteFailureModel.Validation(0, null!);
        Action write = () => RangeWriteFailureModel.Write(null!);
        Action indexedWrite = () => RangeWriteFailureModel.Write(null!, 0);

        validation.Should().Throw<ArgumentNullException>().WithParameterName("error");
        write.Should().Throw<ArgumentNullException>().WithParameterName("error");
        indexedWrite.Should().Throw<ArgumentNullException>().WithParameterName("error");
    }

    [Theory]
    [InlineData(typeof(RangeWriteFailureModel))]
    [InlineData(typeof(IndexedRangeWriteFailureModel))]
    public void Failures_ShouldExposeNoPublicConstructorOrWritableProperty(Type failureType)
    {
        failureType.GetConstructors().Should().BeEmpty();
        failureType.GetProperties().Should().OnlyContain(property => !property.CanWrite);
    }
}
