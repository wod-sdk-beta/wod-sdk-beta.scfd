using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace Scfd.Tests.Unit.Subjects;

/// <summary>The subject reads' opaque cursors: each round-trips; the posts cursor is bound to its subject.</summary>
public sealed class SubjectCursorsTests
{
    [Fact]
    public void Feed_ShouldRoundTrip_AndStartOverWithoutACursor()
    {
        var cursor = SubjectCursors.Feed(987_654_321UL, 42);

        SubjectCursors.TryFeed(cursor, out var transaction, out var row).Should().BeTrue();
        (transaction, row).Should().Be((987_654_321UL, 42L));
        SubjectCursors.TryFeed(null, out transaction, out row).Should().BeTrue();
        (transaction, row).Should().Be((0UL, 0L), "no cursor starts over");
    }

    [Theory]
    [InlineData("not-a-cursor")]
    [InlineData("AAAA")]
    public void Feed_ShouldRefuseAMalformedCursor(string cursor) =>
        SubjectCursors.TryFeed(cursor, out _, out _).Should().BeFalse();

    [Fact]
    public void Feed_ShouldRefuseANegativeRowOrAnOverlongCursor()
    {
        SubjectCursors.TryFeed(PageTokenMapper.Encode([1UL, -1L]), out _, out _).Should().BeFalse();
        SubjectCursors.TryFeed(new string('A', PageTokenMapper.MaxTokenLength + 1), out _, out _).Should().BeFalse();
    }

    [Fact]
    public void Posts_ShouldRoundTripASortKeyWithColons_AndBelongToItsSubject()
    {
        Guid subject = Guid.NewGuid(), post = Guid.NewGuid();
        var cursor = SubjectCursors.Posts(subject, post, "2026-03-14T19:00");

        SubjectCursors.TryPosts(subject, cursor, out var key, out var after).Should().BeTrue();
        (key, after).Should().Be(("2026-03-14T19:00", post));
        SubjectCursors.TryPosts(Guid.NewGuid(), cursor, out _, out _).Should().BeFalse();
        SubjectCursors.TryPosts(subject, "%%%", out _, out _).Should().BeFalse();
        SubjectCursors.TryPosts(subject, SubjectCursors.Feed(1, 1), out _, out _).Should().BeFalse("a feed cursor names no post");
        SubjectCursors.TryFeed(cursor, out _, out _).Should().BeFalse("nor does a posts cursor name an event");
        SubjectCursors.TryPosts(subject, "", out key, out _).Should().BeTrue();
        key.Should().BeNull();
    }
}
