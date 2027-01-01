using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace ScfdAdapters.Tests.Unit.Marketplace;

public sealed class RentalTermsProcessorTests
{
    private const string Model = "fixture-chat";
    private const int DescriptionLimit = 12_000;

    [Fact]
    public async Task Process_ShouldSendNoHalfSurrogatePair_WhenTheDescriptionIsCut()
    {
        var chat = new RecordingChat();
        var services = new ServiceCollection().AddKeyedSingleton<IChatClient>(Model, chat);
        await using var host = services.BuildServiceProvider();
        var kept = new string('a', DescriptionLimit - 1);

        await new RentalTermsProcessor(host).ProcessAsync(Input(kept + "\U0001F3E0 tail"));

        chat.Description.Should().Be(kept);
    }

    private static CaptureProcessInput Input(string text)
    {
        var source = new ContentSourceModel
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri("https://www.olx.uz/"), ReadMethod = ContentSourceReadMethod.Sitemap,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };

        return new(source, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, text, null,
            new Dictionary<string, JsonElement>(), Model, new DirectTrace());
    }

    private sealed class DirectTrace : ICaptureProcessTrace
    {
        public Task<T> RunOperationAsync<T>(
            string key,
            Func<Task<T>> execute,
            Func<T, StepOperationResult>? describe = null)
        {
            return execute();
        }
    }

    private sealed class RecordingChat : IChatClient
    {
        internal string? Description { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Description = messages.Last().Text;

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, """{"terms":[]}""")));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public object? GetService(Type serviceType, object? serviceKey = null)
        {
            return null;
        }

        public void Dispose() { }
    }
}
