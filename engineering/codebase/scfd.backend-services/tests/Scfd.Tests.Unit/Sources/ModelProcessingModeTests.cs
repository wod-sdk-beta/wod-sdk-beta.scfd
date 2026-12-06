using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The per-source model-processing mode beside the older <c>isAiAllowed</c> switch: stored runs and older callers
/// that send only the switch map to <c>auto</c> or <c>off</c>, a mode wins whatever the property order, and an update
/// whose two switches disagree is a conflict.</summary>
public sealed class ModelProcessingModeTests
{
    [Theory]
    [InlineData("""{"isAiAllowed":true}""", ModelProcessingMode.Auto)]
    [InlineData("""{"isAiAllowed":false}""", ModelProcessingMode.Off)]
    [InlineData("""{"isAiAllowed":true,"modelProcessing":"manual"}""", ModelProcessingMode.Manual)]
    [InlineData("""{"modelProcessing":"manual","isAiAllowed":true}""", ModelProcessingMode.Manual)]
    [InlineData("""{"modelProcessing":"off","isAiAllowed":false}""", ModelProcessingMode.Off)]
    [InlineData("{}", ModelProcessingMode.Off)]
    public void PostSource_ShouldReadItsModeFromEitherSwitch_InAnyOrder(string json, ModelProcessingMode expected)
    {
        var stored = JsonSerializer.SerializeToNode(Manual(), JsonOptionsConstants.Default)!.AsObject();
        stored.Remove("isAiAllowed");
        stored.Remove("modelProcessing");
        foreach (var (name, value) in JsonNode.Parse(json)!.AsObject())
            stored[name] = value?.DeepClone();
        var source = stored.Deserialize<PostSourceModel>(JsonOptionsConstants.Default)!;

        source.ModelProcessing.Should().Be(expected);
        source.IsAiAllowed.Should().Be(expected != ModelProcessingMode.Off);
    }

    [Fact]
    public void PostSource_ShouldWriteBothSwitches_SoOlderReadersKeepTheirs()
    {
        var json = JsonSerializer.Serialize(Manual(), JsonOptionsConstants.Default);

        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("isAiAllowed").GetBoolean().Should().BeTrue();
        document.RootElement.GetProperty("modelProcessing").GetString().Should().Be("manual");
    }

    private static PostSourceModel Manual() => new()
    {
        PostPublisherId = Guid.CreateVersion7(),
        Id = Guid.Empty, Family = PostSourceFamily.Site, Handle = "a.example",
        Posture = PostSourcePosture.OwnFetch, Permission = PostSourcePermission.Open,
        ModelProcessing = ModelProcessingMode.Manual, RobotsPolicy = RobotsPolicy.Obey,
        Authority = 50, RetentionClass = "standard", CapabilityPolicy = new CapabilityPolicy(), State = PostSourceState.Active,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    [Fact]
    public void Registration_ShouldStartAutomatic_AndMapTheOlderSwitch()
    {
        new PostSourceRegistration { Family = PostSourceFamily.Site, Handle = "a", PostPublisherId = Guid.NewGuid(),
            Posture = PostSourcePosture.OwnFetch }.ModelProcessing.Should().Be(ModelProcessingMode.Auto);
        new PostSourceRegistration { Family = PostSourceFamily.Site, Handle = "a", PostPublisherId = Guid.NewGuid(),
            Posture = PostSourcePosture.OwnFetch, IsAiAllowed = false }.ModelProcessing.Should().Be(ModelProcessingMode.Off);
    }

    [Theory]
    [InlineData(null, null, null, false)]
    [InlineData(null, true, ModelProcessingMode.Auto, false)]
    [InlineData(null, false, ModelProcessingMode.Off, false)]
    [InlineData(ModelProcessingMode.Manual, null, ModelProcessingMode.Manual, false)]
    [InlineData(ModelProcessingMode.Manual, true, ModelProcessingMode.Manual, false)]
    [InlineData(ModelProcessingMode.Manual, false, ModelProcessingMode.Manual, true)]
    [InlineData(ModelProcessingMode.Off, true, ModelProcessingMode.Off, true)]
    public void Update_ShouldResolveTheMode_AndFlagSwitchesThatDisagree(ModelProcessingMode? mode, bool? isAiAllowed, ModelProcessingMode? expected,
        bool conflict) =>
        new PostSourceUpdate { ModelProcessing = mode, IsAiAllowed = isAiAllowed }.ResolveModelProcessing().Should().Be((expected, conflict));
}
