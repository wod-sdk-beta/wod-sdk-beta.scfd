using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Validators;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Eca.Tests.Unit.ContentPublishers;

public sealed class ContentPublisherSpecValidatorTests
{
    private const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1 1"><path d="M0 0h1v1H0z"/></svg>""";
    private readonly IValidator<ContentPublisherSpec> validator =
        new FluentValidationAdapter<ContentPublisherSpec>([new ContentPublisherSpecValidator()]);

    [Fact]
    public void Validate_ShouldRejectAMissingSpecification()
    {
        AssertInvalid(validator.Validate(null!), string.Empty);
    }

    [Fact]
    public void Validate_ShouldAcceptAnSvgAtTheByteLimit()
    {
        var spec = CreateSpec(ContentPublisherConstants.MaxLogoSizeBytes);

        validator.Validate(spec).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldRejectALogoOneByteOverTheLimit()
    {
        var spec = CreateSpec(ContentPublisherConstants.MaxLogoSizeBytes + 1);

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
        var spec = CreateSpec() with { Key = new OrganizationKey(key) };

        AssertInvalid(validator.Validate(spec), nameof(ContentPublisherSpec.Key));
    }

    [Fact]
    public void Validate_ShouldExplainAWhitespaceKeyAsNotSnakeCase()
    {
        var error = validator.Validate(CreateSpec() with { Key = new OrganizationKey(" publisher") });

        error!.Failures.Should().ContainSingle(failure => failure.Property == nameof(ContentPublisherSpec.Key))
            .Which.Message.Should().Be("Supply the organization key in lowercase snake_case.");
    }

    [Fact]
    public void Validate_ShouldRejectAnUnsetKey_WithOneFailure()
    {
        var error = validator.Validate(CreateSpec() with { Key = default });

        error!.Failures.Should().ContainSingle(failure => failure.Property == nameof(ContentPublisherSpec.Key))
            .Which.Message.Should().Be("Supply the organization key in lowercase snake_case.");
    }

    [Fact]
    public void Validate_ShouldAcceptAKeyAtTheLengthLimit_AndRejectOneOverIt()
    {
        validator.Validate(CreateSpec() with { Key = new OrganizationKey(new string('a', OrganizationKey.MaxLength)) }).Should().BeNull();

        AssertInvalid(validator.Validate(CreateSpec() with { Key = new OrganizationKey(new string('a', OrganizationKey.MaxLength + 1)) }), nameof(ContentPublisherSpec.Key));
    }

    [Fact]
    public void Validate_ShouldRejectTextWithOuterWhitespace()
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Name = " Publisher" }), nameof(ContentPublisherSpec.Name));
        AssertInvalid(validator.Validate(CreateSpec() with { Description = "Example. " }), nameof(ContentPublisherSpec.Description));
    }

    private static ContentPublisherSpec CreateSpec(int? logoSize = null) => new()
    {
        Key = new OrganizationKey("example_publisher"),
        Name = "Example Publisher",
        Description = "Example publisher declaration.",
        Logo = new FileContentSpec
        {
            ContentType = ContentPublisherConstants.LogoContentType,
            Content = Encoding.UTF8.GetBytes(Svg.PadRight(logoSize ?? Svg.Length)),
        },
    };

    private static void AssertInvalid(ValidationError? error, string field)
    {
        error.Should().NotBeNull();
        error!.Failures.Should().ContainSingle(failure => failure.Property == field);
    }
}
