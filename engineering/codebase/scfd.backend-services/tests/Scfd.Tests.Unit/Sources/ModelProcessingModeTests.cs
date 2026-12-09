using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The per-source model-processing mode beside the older <c>isAiAllowed</c> switch: stored runs and older callers
/// that send only the switch map to <c>auto</c> or <c>off</c>, a mode wins whatever the property order, and an update
/// whose two switches disagree is a conflict.</summary>
public sealed class ModelProcessingModeTests
{
    [Theory]
    [InlineData("""{"isAiAllowed":true}""", ModelProcessingModeType.Auto)]
    [InlineData("""{"isAiAllowed":false}""", ModelProcessingModeType.Off)]
    [InlineData("""{"isAiAllowed":true,"modelProcessingModeType":"manual"}""", ModelProcessingModeType.Manual)]
    [InlineData("""{"modelProcessingModeType":"manual","isAiAllowed":true}""", ModelProcessingModeType.Manual)]
    [InlineData("""{"modelProcessingModeType":"off","isAiAllowed":false}""", ModelProcessingModeType.Off)]
    [InlineData("{}", ModelProcessingModeType.Off)]
    public void PostSource_ShouldReadItsModeFromEitherSwitch_InAnyOrder(string json, ModelProcessingModeType expected)
    {
        var stored = JsonSerializer.SerializeToNode(Manual(), JsonOptionsConstants.Default)!.AsObject();
        stored.Remove("isAiAllowed");
        stored.Remove("modelProcessingModeType");
        foreach (var (name, value) in JsonNode.Parse(json)!.AsObject())
            stored[name] = value?.DeepClone();
        var source = stored.Deserialize<PostSourceModel>(JsonOptionsConstants.Default)!;

        source.ModelProcessingModeType.Should().Be(expected);
        source.IsAiAllowed.Should().Be(expected != ModelProcessingModeType.Off);
    }

    [Fact]
    public void PostSource_ShouldWriteBothSwitches_SoOlderReadersKeepTheirs()
    {
        var json = JsonSerializer.Serialize(Manual(), JsonOptionsConstants.Default);

        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("isAiAllowed").GetBoolean().Should().BeTrue();
        document.RootElement.GetProperty("modelProcessingModeType").GetString().Should().Be("manual");
    }

    private static PostSourceModel Manual() => new()
    {
        Key = "test_source", Name = "Test source", ReadMethod = PostSourceReadMethod.Page, Type = PostSourceType.Web, Url = new Uri("https://example.com/"),
        PostPublisherId = Guid.CreateVersion7(),
        Id = Guid.Empty, Permission = PostSourcePermission.Open,
        ModelProcessingModeType = ModelProcessingModeType.Manual, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "standard", CapabilityPolicy = new CapabilityPolicy(), Status = PostSourceStatus.Active,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    [Fact]
    public void Registration_ShouldStartAutomatic_AndMapTheOlderSwitch()
    {
        new PostSourceRegistration {
            Spec = PostSourceSpecs.Web("a", PostSourceReadMethod.Sitemap),
            PostPublisherId = Guid.NewGuid(),
        }.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Auto);
        new PostSourceRegistration {
            Spec = PostSourceSpecs.Web("a", PostSourceReadMethod.Sitemap),
            PostPublisherId = Guid.NewGuid(),
            IsAiAllowed = false,
        }.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
    }

    [Theory]
    [InlineData(null, null, null, false)]
    [InlineData(null, true, ModelProcessingModeType.Auto, false)]
    [InlineData(null, false, ModelProcessingModeType.Off, false)]
    [InlineData(ModelProcessingModeType.Manual, null, ModelProcessingModeType.Manual, false)]
    [InlineData(ModelProcessingModeType.Manual, true, ModelProcessingModeType.Manual, false)]
    [InlineData(ModelProcessingModeType.Manual, false, ModelProcessingModeType.Manual, true)]
    [InlineData(ModelProcessingModeType.Off, true, ModelProcessingModeType.Off, true)]
    public void Update_ShouldResolveTheMode_AndFlagSwitchesThatDisagree(ModelProcessingModeType? mode, bool? isAiAllowed, ModelProcessingModeType? expected,
        bool conflict) =>
        new PostSourceUpdate { ModelProcessingModeType = mode, IsAiAllowed = isAiAllowed }.ResolveModelProcessing().Should().Be((expected, conflict));
}
