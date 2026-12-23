using WoD.Sdk.Beta.Be.Platforms.Enums;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The model-processing mode beside the older <c>isAiAllowed</c> switch: mapping and conflicts.</summary>
public sealed class ModelProcessingModeTests
{
    [Theory]
    [InlineData("""{"isAiAllowed":true}""", ModelProcessingModeType.Auto)]
    [InlineData("""{"isAiAllowed":false}""", ModelProcessingModeType.Off)]
    [InlineData("""{"isAiAllowed":true,"modelProcessingModeType":"manual"}""", ModelProcessingModeType.Manual)]
    [InlineData("""{"modelProcessingModeType":"manual","isAiAllowed":true}""", ModelProcessingModeType.Manual)]
    [InlineData("""{"modelProcessingModeType":"off","isAiAllowed":false}""", ModelProcessingModeType.Off)]
    [InlineData("""{"isAiAllowed":false,"modelProcessingModeType":"auto"}""", ModelProcessingModeType.Auto)]
    [InlineData("""{"modelProcessingModeType":"auto","isAiAllowed":false}""", ModelProcessingModeType.Auto)]
    [InlineData("""{"isAiAllowed":true,"modelProcessingModeType":"off"}""", ModelProcessingModeType.Off)]
    [InlineData("""{"modelProcessingModeType":"off","isAiAllowed":true}""", ModelProcessingModeType.Off)]
    [InlineData("{}", ModelProcessingModeType.Off)]
    public void ContentSource_ShouldReadItsModeFromEitherSwitch_InAnyOrder(string json, ModelProcessingModeType expected)
    {
        var stored = JsonSerializer.SerializeToNode(Manual(), JsonOptionsConstants.Default)!.AsObject();
        stored.Remove("isAiAllowed");
        stored.Remove("modelProcessingModeType");
        foreach (var (name, value) in JsonNode.Parse(json)!.AsObject())
            stored[name] = value?.DeepClone();
        var source = stored.Deserialize<ContentSourceModel>(JsonOptionsConstants.Default)!;

        source.ModelProcessingModeType.Should().Be(expected);
        source.IsAiAllowed.Should().Be(expected != ModelProcessingModeType.Off);
    }

    [Fact]
    public void ContentSource_ShouldWriteBothSwitches_SoOlderReadersKeepTheirs()
    {
        var json = JsonSerializer.Serialize(Manual(), JsonOptionsConstants.Default);

        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("isAiAllowed").GetBoolean().Should().BeTrue();
        document.RootElement.GetProperty("modelProcessingModeType").GetString().Should().Be("manual");
    }

    private static ContentSourceModel Manual() => new()
    {
        Key = "test_source", Name = "Test source", ReadMethod = ContentSourceReadMethod.Page, PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://example.com/"),
        ContentPublisherId = Guid.CreateVersion7(),
        Id = Guid.Empty,
        ModelProcessingModeType = ModelProcessingModeType.Manual, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "standard", CapabilityPolicy = new CapabilityPolicy(), Status = ContentSourceStatus.Active,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    [Fact]
    public void Registration_ShouldStartAutomatic_AndReportTheOlderSwitchFromItsMode()
    {
        var declared = new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("a", ContentSourceReadMethod.Sitemap),
        };

        declared.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Auto);
        declared.IsAiAllowed.Should().BeTrue();
        (declared with { ModelProcessingModeType = ModelProcessingModeType.Off }).IsAiAllowed.Should().BeFalse();
    }
}
