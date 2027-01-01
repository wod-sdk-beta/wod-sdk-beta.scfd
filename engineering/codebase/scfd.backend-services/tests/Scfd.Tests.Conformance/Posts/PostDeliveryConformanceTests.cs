using AwesomeAssertions;
using Scfd.Tests.Conformance.Runs;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Conformance.Posts;

/// <summary>Runs the shared post and pull rules over the PostgreSQL module.</summary>
public sealed class ModulePostDeliveryConformanceTests : PostDeliveryBrokerConformance, IClassFixture<PostModuleFixture>, IDisposable
{
    private readonly PostModuleFixture _fixture;
    private readonly AsyncServiceScope _scope;
    public ModulePostDeliveryConformanceTests(PostModuleFixture fixture)
    {
        _fixture = fixture; _scope = fixture.Services.CreateAsyncScope();
    }
    protected override IRegistrationBroker Registry => _scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(_scope.ServiceProvider);
    protected override IPostBroker Posts => _scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => _scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    protected override IUtcClock Clock => new UtcClock(_fixture.Clock);

    protected override Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type)
    {
        return PostStoreSteps.AddRunAsync(_fixture.ConnectionString, pipelineId, type, Clock);
    }

    protected override Task AnswerTagsAsync(Guid postId)
    {
        return PostStoreSteps.AnswerTagsAsync(_scope.ServiceProvider, postId);
    }

    public void Dispose()
    {
        _scope.Dispose();
    }
}

/// <summary>Runs the same rules through the HTTP client and operator-authorized service routes.</summary>
public sealed class ClientPostDeliveryConformanceTests(PostClientFixture fixture) : PostDeliveryBrokerConformance, IClassFixture<PostClientFixture>
{
    // The client's serializer has no name for an undefined member, so the capture never leaves it.
    protected override AppErrorType UnknownRoleRefusal => AppErrorType.SerializationFailed;
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => fixture.Services.GetRequiredService<IDeliveryBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);

    protected override Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type)
    {
        return PostStoreSteps.AddRunAsync(fixture.ConnectionString, pipelineId, type, Clock);
    }

    protected override async Task AnswerTagsAsync(Guid postId)
    {
        await using var scope = fixture.HostServices.CreateAsyncScope();
        await PostStoreSteps.AnswerTagsAsync(scope.ServiceProvider, postId);
    }
}

/// <summary>Runs the same rules over the test kit's in-memory consumer fakes.</summary>
public sealed class FakePostDeliveryConformanceTests : PostDeliveryBrokerConformance
{
    private static readonly FakeRegistrationBroker Registration = new(SystemUtcClock.Instance);
    private static readonly FakePostBroker PostStore = new(Registration, SystemUtcClock.Instance);
    private static readonly FakeDeliveryBroker DeliveryStore = new(PostStore, Registration, SystemUtcClock.Instance, [PostDeliveryBrokerConformance.TagQuietFilter]);
    protected override IRegistrationBroker Registry => Registration;
    protected override IContentSourceDeclarer Declarer => Registration;
    protected override IPostBroker Posts => PostStore;
    protected override IDeliveryBroker Delivery => DeliveryStore;
    protected override IUtcClock Clock => SystemUtcClock.Instance;
    protected override Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type)
    {
        var run = Guid.CreateVersion7();
        PostStore.RegisterRun(run, contentSourceId, pipelineId, type);

        return Task.FromResult(run);
    }
    protected override Task AnswerTagsAsync(Guid postId)
    {
        PostStore.WriteTags(postId, [new PostTag { Tag = "type:event", TierLevel = ExtractionTierLevel.SmallModel }]);

        return Task.CompletedTask;
    }
}

/// <summary>Takes the steps no contract call offers in a PostgreSQL store: a finished run and a tag answer.</summary>
internal static class PostStoreSteps
{
    internal static async Task<Guid> AddRunAsync(
        string connectionString,
        Guid pipelineId,
        WorkType type,
        IUtcClock clock)
    {
        var now = clock.UtcNow;
        var run = new RunModel { Id = Guid.CreateVersion7(now), PipelineId = pipelineId, Type = type, Status = RunStatus.Completed, QueuedAtUtc = now, StartedAtUtc = now, FinishedAtUtc = now };
        await RunSeedWriter.WriteAsync(connectionString, [run]);

        return run.Id;
    }

    internal static async Task AnswerTagsAsync(IServiceProvider services, Guid postId)
    {
        var posts = services.GetRequiredService<ModulePostBroker>();
        var post = (await posts.GetPostAsync(postId)).Should().BeOfType<Result<PostModel>.Success>().Subject.Value;
        var written = await posts.WriteTagsAsync(new PostTagsRecord(postId, PostTagsContent.Hash(post.Base), post.Revision, ExtractionStatus.Done, null, 1, null, null, "test",
            new ValidatedPostTags("event", [], ["fashion-week"], null, "upcoming", 1, "en", 1m, null, []), null, null), CancellationToken.None);

        written.NewRevision.Should().Be(post.Revision + 1);
    }
}
