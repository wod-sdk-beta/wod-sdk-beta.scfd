using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>What callers get who send one call at once, as a client that repeats an unanswered one does.</summary>
[Collection("Post delivery transactions")]
public sealed class EqualCallsAtOnceTests
{
    private const int Callers = 6;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Subscribe_ShouldAddOneSubscriptionWithOneBackfill_AndRefuseTheOthersAlike(bool isSelector)
    {
        await using var host = await StartAsync();
        var declaration = isSelector
            ? new SubscriptionDeclaration { TenantId = host.TenantId, Name = "all", Selector = new(), BackfillModeType = BackfillModeType.Live }
            : new SubscriptionDeclaration { TenantId = host.TenantId, PipelineId = host.PipelineId, BackfillModeType = BackfillModeType.Live };

        var answers = await AtOnceAsync(host, services => services.GetRequiredService<IDeliveryBroker>().SubscribeAsync(declaration));

        var id = (await host.ScalarAsync<Guid[]>("SELECT array_agg(id) FROM scfd.subscriptions")).Should().ContainSingle().Subject;
        answers.OfType<Result<SubscriptionModel>.Success>().Select(answer => answer.Value.Id).Should().Equal(id);
        answers.OfType<Result<SubscriptionModel>.Failure>().Select(answer => (answer.Error.Type, answer.Error.Message)).Distinct().Should().ContainSingle()
            .Which.Type.Should().Be(AppErrorType.Conflict);
        (await host.ScalarAsync<string>("SELECT string_agg(type||' '||subscription_id,',') FROM scfd.subscription_event")).Should().Be($"post.new {id}");
    }

    [Fact]
    public async Task SetSelector_ShouldRaiseTheVersionOnce_AndAnswerEveryCallerWithIt()
    {
        await using var host = await StartAsync();
        var id = (await host.Delivery.SubscribeAsync(new() { TenantId = host.TenantId, Name = "all", Selector = new() })).ValueOrThrow().Id;
        var update = new SelectorUpdate { Selector = new() { Topics = ["textile"] } };

        var answers = await AtOnceAsync(host, services => services.GetRequiredService<IDeliveryBroker>().SetSelectorAsync(id, update));

        answers.Select(answer => answer.ValueOrThrow()).Count(answer => answer.IsUpdated).Should().Be(1);
        answers.Select(answer => answer.ValueOrThrow().Subscription.SelectorVersion).Distinct().Should().Equal(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_selectors")).Should().Be(2);
    }

    [Fact]
    public async Task Archive_ShouldEndTheSubscription_AndAnswerEveryCallerAlike()
    {
        await using var host = await StartAsync();
        var id = (await host.Delivery.SubscribeAsync(new() { TenantId = host.TenantId, PipelineId = host.PipelineId })).ValueOrThrow().Id;

        var answers = await AtOnceAsync(host, services => services.GetRequiredService<IDeliveryBroker>().SetStateAsync(id, SubscriptionStatus.Archived));

        answers.Select(answer => answer.ValueOrThrow().Status).Should().OnlyContain(status => status == SubscriptionStatus.Archived);
        (await host.Delivery.SubscribeAsync(new() { TenantId = host.TenantId, PipelineId = host.PipelineId })).ValueOrThrow().Id.Should().NotBe(id, "the ended one is no equal of a new one");
    }

    [Fact]
    public async Task RevokeApiKey_ShouldAnswerEveryCallerWithTheStoredTime()
    {
        await using var host = await StartAsync();
        var key = (await host.Registry.IssueApiKeyAsync(host.TenantId, new() { Name = "reader", Scopes = [ScfdScopeConstants.EventsRead] })).ValueOrThrow().Key.Id;

        var answers = await AtOnceAsync(host, services => services.GetRequiredService<IRegistrationBroker>().RevokeApiKeyAsync(host.TenantId, key));

        var stored = (await host.Registry.GetApiKeyAsync(key)).ValueOrThrow().RevokedAtUtc;
        stored.Should().NotBeNull();
        answers.Select(answer => answer.ValueOrThrow().RevokedAtUtc).Should().OnlyContain(revokedAt => revokedAt == stored, "a key is revoked once");
    }

    /// <summary>Starts a host with one post, whose clock never reads the same time twice.</summary>
    private static async Task<PostHost> StartAsync()
    {
        var host = await PostHost.StartAsync();
        host.Clock.AutoAdvanceAmount = TimeSpan.FromSeconds(1);
        const string text = "A concert in the park.";
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, PostStoreTests.Capture(host, "one", text), PostStoreTests.Envelope("Concert", text))).ValueOrThrow();

        return host;
    }

    /// <summary>Sends a call from several callers at the same moment, each over services of its own.</summary>
    private static async Task<T[]> AtOnceAsync<T>(PostHost host, Func<IServiceProvider, Task<T>> call)
    {
        using var ready = new Barrier(Callers);

        return await Task.WhenAll(Enumerable.Range(0, Callers).Select(_ => Task.Factory.StartNew(async () =>
        {
            await using var services = host.BuildServicesOfOneConnection();
            await using var scope = services.CreateAsyncScope();
            ready.SignalAndWait(TimeSpan.FromSeconds(20)).Should().BeTrue();

            return await call(scope.ServiceProvider);
        }, TaskCreationOptions.LongRunning).Unwrap()));
    }
}
