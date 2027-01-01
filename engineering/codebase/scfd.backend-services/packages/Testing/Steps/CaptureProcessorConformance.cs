using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Steps;

/// <summary>Specifies what the engine assumes of the registered set of <see cref="ICaptureProcessor"/>s.</summary>
/// <remarks>Override a case with <c>[Fact(Skip = "reason")]</c> to skip it.</remarks>
public abstract class CaptureProcessorConformance
{
    /// <summary>Holds the longest processor key a stage setting accepts.</summary>
    private const int MaxKeyLength = 100;

    /// <summary>Gets every processor the host registers, each as the host resolves it.</summary>
    protected abstract IReadOnlyList<ICaptureProcessor> Processors { get; }

    /// <summary>The suite holds the processors, so no case passes by looping over nothing.</summary>
    [Fact]
    public virtual void Processors_ShouldNotBeEmpty()
    {
        Processors.Should().NotBeEmpty();
    }

    /// <summary>The built-in saved-reading processor is registered, as a stage with no processor resolves it.</summary>
    [Fact]
    public virtual void Processors_ShouldIncludeTheDefaultProcessor()
    {
        Processors.Select(processor => processor.Key).Should().Contain(ICaptureProcessor.DefaultKey,
            "a stage that names no processor resolves the default key");
    }

    /// <summary>A key names one processor, so a repeated key cannot shadow another.</summary>
    [Fact]
    public virtual void Key_ShouldBeUniqueAcrossTheRegisteredSet_SoNoProcessorIsSilentlyShadowed()
    {
        Processors.Select(processor => processor.Key).Should().OnlyHaveUniqueItems("the host resolves a processor by its key");
    }

    /// <summary>A stage setting holds a processor key of at most 100 characters.</summary>
    [Fact]
    public virtual void Key_ShouldFitTheStageSetting()
    {
        Processors.Select(processor => processor.Key).Should().OnlyContain(key => !string.IsNullOrEmpty(key) && key.Length <= MaxKeyLength,
            $"a stage's processor setting holds 1 to {MaxKeyLength} characters");
    }
}
