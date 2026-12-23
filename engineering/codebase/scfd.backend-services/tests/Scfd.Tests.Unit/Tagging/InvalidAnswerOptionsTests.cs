using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.Tagging;

/// <summary>The number of invalid answers a text may cost, one setting name for both passes.</summary>
public sealed class InvalidAnswerOptionsTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    [InlineData(20, true)]
    public void MaxInvalidAnswers_ShouldBeOneOrMore(int max, bool isValid)
    {
        var tags = Read<PostTagsOptions>(services => services.AddScfdPostTags().Configure(options => options.MaxInvalidAnswers = max));
        var extraction = Read<PostExtractionOptions>(services => services.AddScfdPostExtraction().Configure(options => options.MaxInvalidAnswers = max));

        if (isValid)
        {
            tags().MaxInvalidAnswers.Should().Be(max);
            extraction().MaxInvalidAnswers.Should().Be(max);
            return;
        }

        tags.Should().Throw<OptionsValidationException>().Which.Failures.Should().Equal("Scfd:Processing:Tags:MaxInvalidAnswers must be 1 or more.");
        extraction.Should().Throw<OptionsValidationException>().Which.Failures.Should()
            .Equal("Scfd:Processing:Extraction:MaxInvalidAnswers must be 1 or more.");
    }

    [Fact]
    public void MaxInvalidAnswers_ShouldBeThreeByDefault()
    {
        Read<PostTagsOptions>(services => services.AddScfdPostTags())().MaxInvalidAnswers.Should().Be(3);
        Read<PostExtractionOptions>(services => services.AddScfdPostExtraction())().MaxInvalidAnswers.Should().Be(3);
    }

    private static Func<T> Read<T>(Action<IServiceCollection> add) where T : class
    {
        var services = new ServiceCollection();
        add(services);

        return () =>
        {
            using var provider = services.BuildServiceProvider();
            return provider.GetRequiredService<IOptions<T>>().Value;
        };
    }
}
