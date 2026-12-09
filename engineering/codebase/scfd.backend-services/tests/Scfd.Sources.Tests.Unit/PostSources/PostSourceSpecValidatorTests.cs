using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;

namespace Scfd.Sources.Tests.Unit.PostSources;

public sealed class PostSourceSpecValidatorTests
{
    private readonly IValidator<PostSourceSpec> validator =
        new FluentValidationAdapter<PostSourceSpec>([new PostSourceSpecValidator()]);

    [Fact]
    public void Validate_ShouldAcceptAWebSource()
    {
        validator.Validate(CreateSpec()).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldRejectAMissingSpecification()
    {
        AssertInvalid(validator.Validate(null!), string.Empty);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Olx_uz_website")]
    [InlineData("olx_uz_website\n")]
    public void Validate_ShouldRejectAKeyThatIsNotLowercaseSnakeCase(string key)
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Key = key }), nameof(PostSourceSpec.Key));
    }

    [Fact]
    public void Validate_ShouldAcceptAKeyThatDoesNotStartWithThePublisherKey()
    {
        validator.Validate(CreateSpec() with { Key = "other_publisher_website" }).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptAKeyAtTheLimitAndRejectOneOverIt()
    {
        var atLimit = new string('k', PostSourceConstants.MaxKeyLength);

        validator.Validate(CreateSpec() with { Key = atLimit }).Should().BeNull();
        AssertInvalid(validator.Validate(CreateSpec() with { Key = atLimit + "k" }), nameof(PostSourceSpec.Key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Olx_uz")]
    public void Validate_ShouldRejectANoncanonicalPublisherKey(string publisherKey)
    {
        AssertInvalid(validator.Validate(CreateSpec() with { PostPublisherKey = publisherKey }), nameof(PostSourceSpec.PostPublisherKey));
    }

    [Fact]
    public void Validate_ShouldRejectAnUndefinedType()
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Type = (PostSourceType)int.MaxValue }), nameof(PostSourceSpec.Type));
    }

    [Fact]
    public void Validate_ShouldRejectANameWithOuterWhitespaceOrOverTheLimit()
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Name = "" }), nameof(PostSourceSpec.Name));
        AssertInvalid(validator.Validate(CreateSpec() with { Name = "OLX " }), nameof(PostSourceSpec.Name));
        AssertInvalid(validator.Validate(CreateSpec() with { Name = new string('n', PostSourceConstants.MaxNameLength + 1) }), nameof(PostSourceSpec.Name));
    }

    [Fact]
    public void Validate_ShouldRequireAUrlFromEverySource()
    {
        foreach (var type in Enum.GetValues<PostSourceType>())
            AssertInvalid(validator.Validate(CreateSpec() with { Type = type, Url = null! }), nameof(PostSourceSpec.Url));
    }

    [Fact]
    public void Validate_ShouldRejectAUrlThatIsNotAbsoluteHttpOrHttpsOrIsOverTheLimit()
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Url = new Uri("/events", UriKind.Relative) }), nameof(PostSourceSpec.Url));
        AssertInvalid(validator.Validate(CreateSpec() with { Url = new Uri("ftp://olx.uz/") }), nameof(PostSourceSpec.Url));
        AssertInvalid(validator.Validate(CreateSpec() with { Url = new Uri("mailto:desk@olx.uz") }), nameof(PostSourceSpec.Url));
        AssertInvalid(validator.Validate(CreateSpec() with { Url = new Uri("https://olx.uz/" + new string('p', PostSourceConstants.MaxUrlLength)) }), nameof(PostSourceSpec.Url));
        validator.Validate(CreateSpec() with { Url = new Uri("http://olx.uz/") }).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptAReadMethodFromEveryType()
    {
        foreach (var type in Enum.GetValues<PostSourceType>())
        foreach (var readMethod in Enum.GetValues<PostSourceReadMethod>())
            validator.Validate(CreateSpec(type) with { ReadMethod = readMethod }).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldRejectAnUndefinedReadMethod()
    {
        foreach (var type in Enum.GetValues<PostSourceType>())
            AssertInvalid(
                validator.Validate(CreateSpec(type) with { ReadMethod = (PostSourceReadMethod)int.MaxValue }),
                nameof(PostSourceSpec.ReadMethod));
    }

    private static PostSourceSpec CreateSpec(PostSourceType type = PostSourceType.Web) => new()
    {
        Key = "olx_uz_website",
        PostPublisherKey = "olx_uz",
        Name = "OLX",
        Type = type,
        Url = new Uri(type switch
        {
            PostSourceType.Telegram => "https://t.me/olx_uz",
            PostSourceType.Instagram => "https://www.instagram.com/olx_uz/",
            _ => "https://olx.uz/",
        }),
        ReadMethod = PostSourceReadMethod.Page,
    };

    private static void AssertInvalid(ValidationError? error, string field)
    {
        error.Should().NotBeNull();
        error!.Failures.Should().ContainSingle(failure => failure.Property == field);
    }
}
