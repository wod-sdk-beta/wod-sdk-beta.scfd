using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace Scfd.Tests.Unit.Delivery;

/// <summary>Checks what a pipeline subscription receives of a post, and when a verdict or an update is news.</summary>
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
    public void Choose_ShouldSendPostNew_OnlyWhenALifecycleWriteBringsTheUnseenPostBackLive()
    {
        foreach (var type in LifecycleTypes)
        {
            Choose(type, PostStatus.Live, isArriving: true).Should().Be(DeliveryEventType.PostNew);
            Choose(type, PostStatus.Live).Should().BeNull("the post was live before {0} too", type);
            Choose(type, PostStatus.Suspect, isArriving: true).Should().BeNull();
        }
    }

    [Fact]
    public void Choose_ShouldSendPostNew_WhenAChangeIsHowTheUnseenPostArrives()
    {
        foreach (var status in new[] { PostStatus.Live, PostStatus.Suspect })
            Choose(DeliveryEventType.PostChanged, status, isArriving: true).Should().Be(DeliveryEventType.PostNew);
        Choose(DeliveryEventType.PostChanged, PostStatus.Gone, isArriving: true).Should().BeNull();
        Choose(DeliveryEventType.PostUnmerged, PostStatus.Suspect, isArriving: true).Should().BeNull("a lifecycle write announces a live post only");
    }

    [Fact]
    public void Choose_ShouldSendTheWritesOwnType_ToWhoHoldsThePost()
    {
        foreach (var status in new[] { PostStatus.Live, PostStatus.Gone })
            ChannelDeliveryRules.Choose(DeliveryEventType.PostChanged, true, wasSeen: true, isUnmatched: false, isStateUpdated: false, status, isArriving: true)
                .Should().Be(DeliveryEventType.PostChanged);
    }

    [Theory]
    [InlineData(PostStatus.Gone, PostStatus.Live, true)]
    [InlineData(PostStatus.Suspect, PostStatus.Live, true)]
    [InlineData(PostStatus.Gone, PostStatus.Suspect, true)]
    [InlineData(PostStatus.Live, PostStatus.Live, false)]
    [InlineData(PostStatus.Suspect, PostStatus.Suspect, false)]
    [InlineData(PostStatus.Live, PostStatus.Suspect, false)]
    [InlineData(PostStatus.Suspect, PostStatus.Gone, false)]
    [InlineData(PostStatus.Gone, null, false)]
    [InlineData(null, PostStatus.Live, false)]
    public void IsReturning_ShouldCompareThePostBeforeAndAfterTheWrite(
        PostStatus? before,
        PostStatus? after,
        bool expected)
    {
        ChannelDeliveryRules.IsReturning(before, after).Should().Be(expected);
    }

    [Theory]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, true, true, false, true)]
    [InlineData(false, true, false, true, true)]
    [InlineData(false, true, true, true, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(true, false, false, false, true)]
    [InlineData(null, true, false, true, false)]
    [InlineData(null, false, false, true, false)]
    public void IsVerdictNew_ShouldCompareWithTheLog_AndForAnUnseenPostWithTheVerdictBefore(
        bool? verdict,
        bool wasSeen,
        bool isUnmatched,
        bool wasPassing,
        bool expected)
    {
        ChannelDeliveryRules.IsVerdictNew(verdict, wasSeen, isUnmatched, wasPassing).Should().Be(expected);
    }

    [Theory]
    [InlineData("""{"base":{"title":"A","tags":["y"],"extras":{"postTags":{}}},"links":[{"id":"1","status":"suspect"}]}""", true)]
    [InlineData("""{"base":{"title":"B"},"links":[{"id":"1"}]}""", false)]
    [InlineData("""{"base":{"title":"A"},"links":[{"id":"1"},{"id":"2"}]}""", false)]
    [InlineData("""{"base":{"title":"A"},"links":[{"id":"2"}]}""", false)]
    public void IsTagOnlyUpdate_ShouldAllowOnlyTags_AndNoOtherSetOfLinks(string current, bool expected)
    {
        ChannelDeliveryRules.IsTagOnlyUpdate(JsonNode.Parse("""{"base":{"title":"A","tags":["x"]},"links":[{"id":"1"}]}"""), JsonNode.Parse(current)).Should().Be(expected);
    }

    private static DeliveryEventType? Choose(
        DeliveryEventType type,
        PostStatus? status,
        bool isArriving = false)
    {
        return ChannelDeliveryRules.Choose(type, true, wasSeen: false, isUnmatched: false, isStateUpdated: true, status, isArriving);
    }
}
