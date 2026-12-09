using System.Text;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Files.Content;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Validators;

namespace Scfd.Sources.Tests.Unit.PostPublishers;

public sealed class PostPublisherSpecValidatorTests
{
    private const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1 1"><path d="M0 0h1v1H0z"/></svg>""";
    private readonly IValidator<PostPublisherSpec> validator =
        new FluentValidationAdapter<PostPublisherSpec>([new PostPublisherSpecValidator()]);

    [Fact]
    public void Validate_ShouldRejectAMissingSpecification()
    {
        AssertInvalid(validator.Validate(null!), string.Empty);
    }

    [Fact]
    public void Validate_ShouldAcceptAnSvgAtTheByteLimit()
    {
        var spec = CreateSpec(PostPublisherConstants.MaxLogoSizeBytes);

        validator.Validate(spec).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldRejectALogoOneByteOverTheLimit()
    {
        var spec = CreateSpec(PostPublisherConstants.MaxLogoSizeBytes + 1);

        AssertInvalid(validator.Validate(spec), "Logo.Content");
    }

    [Fact]
    public void Validate_ShouldRejectEmptyLogoContent()
    {
        var spec = CreateSpec();
        spec = spec with { Logo = spec.Logo with { Content = ReadOnlyMemory<byte>.Empty } };

        AssertInvalid(validator.Validate(spec), "Logo.Content");
    }

    [Theory]
    [InlineData("")]
    [InlineData("image/png")]
    [InlineData("IMAGE/SVG+XML")]
    public void Validate_ShouldRequireTheCanonicalSvgContentType(string contentType)
    {
        var spec = CreateSpec();
        spec = spec with { Logo = spec.Logo with { ContentType = contentType } };

        AssertInvalid(validator.Validate(spec), "Logo.ContentType");
    }

    [Theory]
    [InlineData("Publisher")]
    [InlineData("publisher\n")]
    public void Validate_ShouldRejectANoncanonicalKey(string key)
    {
        var spec = CreateSpec() with { Key = key };

        AssertInvalid(validator.Validate(spec), nameof(PostPublisherSpec.Key));
    }

    [Fact]
    public void Validate_ShouldExplainAWhitespaceKeyAsNotSnakeCase()
    {
        var error = validator.Validate(CreateSpec() with { Key = " publisher" });

        error!.Failures.Should().ContainSingle(failure => failure.Property == nameof(PostPublisherSpec.Key))
            .Which.Message.Should().Be("Supply the publisher key in lowercase snake_case.");
    }

    [Fact]
    public void Validate_ShouldRejectTextWithOuterWhitespace()
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Name = " Publisher" }), nameof(PostPublisherSpec.Name));
        AssertInvalid(validator.Validate(CreateSpec() with { Description = "Example. " }), nameof(PostPublisherSpec.Description));
    }

    private static PostPublisherSpec CreateSpec(int? logoSize = null) => new()
    {
        Key = "example_publisher",
        Name = "Example Publisher",
        Description = "Example publisher declaration.",
        Logo = new FileContentSpec
        {
            ContentType = PostPublisherConstants.LogoContentType,
            Content = Encoding.UTF8.GetBytes(Svg.PadRight(logoSize ?? Svg.Length)),
        },
    };

    private static void AssertInvalid(ValidationError? error, string field)
    {
        error.Should().NotBeNull();
        error!.Failures.Should().ContainSingle(failure => failure.Property == field);
    }
}
