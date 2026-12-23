using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>A suspended tenant gets no new subscription; no product code suspends one, so SQL does.</summary>
[Collection("Post delivery transactions")]
public sealed class SuspendedTenantTests
{
    [Fact]
    public async Task Subscribe_ShouldRefuseAChannelAndASelector_WhenTheTenantIsSuspended()
    {
        await using var host = await PostHost.StartAsync();
        await host.ScalarAsync<int>("UPDATE scfd.tenants SET status='suspended' WHERE id=@tenant RETURNING 1", ("tenant", host.TenantId));

        var channel = await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, PipelineId = host.PipelineId });
        var selector = await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "events",
            Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "sports" }] },
        });

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscriptions")).Should().Be(0, "a suspended tenant subscribes nothing");
        channel.Should().BeOfType<Result<SubscriptionModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.NotFound);
        selector.Should().BeOfType<Result<SubscriptionModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.NotFound);
    }
}
