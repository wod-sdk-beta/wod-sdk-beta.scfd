using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace Scfd.Tests.Unit.Delivery;

/// <summary>Checks what a pipeline subscription receives first of a post it has never seen.</summary>
public sealed class ChannelDeliveryRulesTests
{
    private static readonly DeliveryEventType[] ContentTypes = [DeliveryEventType.PostNew, DeliveryEventType.PostChanged, DeliveryEventType.PostExtracted];
    private static readonly DeliveryEventType[] LifecycleTypes = [DeliveryEventType.LinkState, DeliveryEventType.PostMerged, DeliveryEventType.PostUnmerged];

    [Fact]
    public void Choose_ShouldSendAContentWrite_WhenTheUnseenPostIsLiveOrSuspect()
    {
        foreach (var type in ContentTypes)
            foreach (var status in new[] { PostStatus.Live, PostStatus.Suspect })
                Choose(type, status).Should().Be(type);
    }

    [Fact]
    public void Choose_ShouldSendNothing_WhenTheUnseenPostIsGoneOrMerged()
    {
        foreach (var type in ContentTypes.Concat(LifecycleTypes))
            foreach (PostStatus? status in new PostStatus?[] { PostStatus.Gone, null })
                Choose(type, status).Should().BeNull("{0} announces no post that is not there to read", type);
    }

    [Fact]
    public void Choose_ShouldSendPostNew_OnlyWhenALifecycleWriteLeavesTheUnseenPostLive()
    {
        foreach (var type in LifecycleTypes)
        {
            Choose(type, PostStatus.Live).Should().Be(DeliveryEventType.PostNew);
            Choose(type, PostStatus.Suspect).Should().BeNull();
        }
    }

    [Fact]
    public void Choose_ShouldStillSendAWriteOfAGonePost_ToWhoHoldsIt() =>
        ChannelDeliveryRules.Choose(DeliveryEventType.PostChanged, true, wasSeen: true, isUnmatched: false, isStateUpdated: false, PostStatus.Gone)
            .Should().Be(DeliveryEventType.PostChanged);

    private static DeliveryEventType? Choose(DeliveryEventType type, PostStatus? status) =>
        ChannelDeliveryRules.Choose(type, true, wasSeen: false, isUnmatched: false, isStateUpdated: true, status);
}
