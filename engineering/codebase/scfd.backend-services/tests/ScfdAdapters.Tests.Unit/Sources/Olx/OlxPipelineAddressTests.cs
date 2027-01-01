using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Unit.Sources.Olx;

/// <summary>A pipeline cannot be saved with a start address OLX's <c>robots.txt</c> disallows.</summary>
public sealed class OlxPipelineAddressTests
{
    private const string Catalog = "https://www.olx.uz/nedvizhimost/kvartiry/tashkent/";

    [Theory]
    [InlineData("?search%5Border%5D=created_at%3Adesc", "/*?*search[")]
    [InlineData("?q=desk&search%5bfilter_float_price%3ato%5d=1000", "/*?*search[")]
    [InlineData("?search[district_id]=4", "/*?*search[")]
    [InlineData("?reason=promoted", "/*?*reason=")]
    public void ValidatePipeline_ShouldRefuseAFilteredAddress_NamingTheRule(string query, string rule)
    {
        var refused = Validate(RobotsPolicyType.Obey, new() { Url = Catalog + query }).Should().BeOfType<Result.Failure>().Subject.Error;

        refused.Type.Should().Be(AppErrorType.Validation);
        refused.Message.Should().Contain("robots.txt").And.Contain($"({rule})");
        refused.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainSingle().Which.Property.Should().Be("Scope.Url");
    }

    [Fact]
    public void ValidatePipeline_ShouldRefuseAFilterGivenAsAParameter()
    {
        var scope = new PipelineScope { Url = Catalog, Parameters = new Dictionary<string, string> { ["search[order]"] = "created_at:desc" } };

        Validate(RobotsPolicyType.Obey, scope).Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be("Scope.Parameters");
    }

    [Theory]
    [InlineData("")]
    [InlineData("?q=search")]
    [InlineData("?q=desk&page=2")]
    public void ValidatePipeline_ShouldAcceptAnAddressTheRulesPermit(string query)
    {
        Validate(RobotsPolicyType.Obey, new() { Url = Catalog + query }).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ValidatePipeline_ShouldAcceptAFilteredAddress_WhenTheSourceIsReadWhateverRobotsSays()
    {
        Validate(RobotsPolicyType.Ignore, new() { Url = Catalog + "?search[order]=created_at:desc" }).IsSuccess.Should().BeTrue();
    }

    private static Result Validate(RobotsPolicyType policy, PipelineScope scope)
    {
        return new OlxSourceAdapter().ValidatePipeline(new ContentSourceModel
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.CreateVersion7(), Key = "olx_uz_website", Name = "OLX", PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri("https://www.olx.uz/"), ReadMethod = ContentSourceReadMethod.Page, RobotsPolicyType = policy,
            RetentionClass = "standard", CapabilityPolicy = new(), Status = ContentSourceStatus.Active,
            StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        }, scope, new PipelineLimits());
    }
}
