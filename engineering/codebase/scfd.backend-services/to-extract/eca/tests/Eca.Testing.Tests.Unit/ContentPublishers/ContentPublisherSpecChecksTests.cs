using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentPublishers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Eca.Testing.Tests.Unit.ContentPublishers;

public sealed class ContentPublisherSpecChecksTests
{
    private const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1 1"><path d="M0 0h1v1H0z"/></svg>""";
    [Fact]
    public void Validate_ShouldRejectAMissingSpecification()
    {
        AssertInvalid(ContentPublisherSpecChecks.SpecValid(null!), string.Empty);
    }

    [Fact]
    public void Validate_ShouldAcceptAnSvgAtTheByteLimit()
    {
        var spec = CreateSpec(ContentPublisherConstants.MaxLogoSizeBytes);

        ContentPublisherSpecChecks.SpecValid(spec).Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldRejectALogoOneByteOverTheLimit()
    {
        var spec = CreateSpec(ContentPublisherConstants.MaxLogoSizeBytes + 1);

        AssertInvalid(ContentPublisherSpecChecks.SpecValid(spec), "Logo.Content");
    }

    [Fact]
    public void Validate_ShouldRejectEmptyLogoContent()
    {
        var spec = CreateSpec();
        spec = spec with { Logo = spec.Logo with { Content = ReadOnlyMemory<byte>.Empty } };

        AssertInvalid(ContentPublisherSpecChecks.SpecValid(spec), "Logo.Content");
    }

    [Fact]
    public void Validate_ShouldRejectANullLogo_WithoutThrowing()
    {
        var spec = CreateSpec() with { Logo = null! };

        var failures = ContentPublisherSpecChecks.SpecValid(spec);

        failures.Should().ContainSingle().Which.Should().Be(nameof(ContentPublisherSpec.Logo) + ": " + "Supply the publisher logo.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("image/png")]
    [InlineData("IMAGE/SVG+XML")]
    public void Validate_ShouldRequireTheCanonicalSvgContentType(string contentType)
    {
        var spec = CreateSpec();
        spec = spec with { Logo = spec.Logo with { ContentType = contentType } };

        AssertInvalid(ContentPublisherSpecChecks.SpecValid(spec), "Logo.ContentType");
    }

    [Theory]
    [InlineData("Publisher")]
    [InlineData("publisher\n")]
    public void Validate_ShouldRejectANoncanonicalKey(string key)
    {
        var spec = CreateSpec() with { Key = new OrganizationKey(key) };

        AssertInvalid(ContentPublisherSpecChecks.SpecValid(spec), nameof(ContentPublisherSpec.Key));
    }

    [Fact]
    public void Validate_ShouldExplainAWhitespaceKeyAsNotSnakeCase()
    {
        var error = ContentPublisherSpecChecks.SpecValid(CreateSpec() with { Key = new OrganizationKey(" publisher") });

        error.Should().ContainSingle().Which.Should().Be(nameof(ContentPublisherSpec.Key) + ": " + "Supply the organization key in lowercase snake_case.");
    }

    [Fact]
    public void Validate_ShouldRejectAnUnsetKey_WithOneFailure()
    {
        var error = ContentPublisherSpecChecks.SpecValid(CreateSpec() with { Key = default });

        error.Should().ContainSingle().Which.Should().Be(nameof(ContentPublisherSpec.Key) + ": " + "Supply the organization key in lowercase snake_case.");
    }

    [Fact]
    public void Validate_ShouldAcceptAKeyAtTheLengthLimit_AndRejectOneOverIt()
    {
        ContentPublisherSpecChecks.SpecValid(CreateSpec() with { Key = new OrganizationKey(new string('a', OrganizationKey.MaxLength)) }).Should().BeEmpty();

        AssertInvalid(ContentPublisherSpecChecks.SpecValid(CreateSpec() with { Key = new OrganizationKey(new string('a', OrganizationKey.MaxLength + 1)) }), nameof(ContentPublisherSpec.Key));
    }

    [Fact]
    public void Validate_ShouldRejectTextWithOuterWhitespace()
    {
        AssertInvalid(ContentPublisherSpecChecks.SpecValid(CreateSpec() with { Name = " Publisher" }), nameof(ContentPublisherSpec.Name));
        AssertInvalid(ContentPublisherSpecChecks.SpecValid(CreateSpec() with { Description = "Example. " }), nameof(ContentPublisherSpec.Description));
    }

    /// <summary>G6: two specifications that share a key fail once, on the key.</summary>
    [Fact]
    public void SpecsValid_ShouldFail_TwoSpecificationsThatShareAKey()
    {
        ContentPublisherSpecChecks.SpecsValid([CreateSpec(), CreateSpec()]).Should().ContainSingle().Which.Should().Contain(": Key: ");
    }

    private static ContentPublisherSpec CreateSpec(int? logoSize = null)
    {
        return new()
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
    }

    private static void AssertInvalid(IReadOnlyList<string> failures, string field)
    {
        (field.Length == 0 ? failures : failures.Where(failure => failure.StartsWith(field + ": ", StringComparison.Ordinal)))
            .Should().ContainSingle();
    }
}
