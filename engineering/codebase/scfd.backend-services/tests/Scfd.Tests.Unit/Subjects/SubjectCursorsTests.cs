using System.Text;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

namespace Scfd.Tests.Unit.Subjects;

/// <summary>The opaque cursors of the subject reads: each round-trips and belongs to its container or subject.</summary>
public sealed class SubjectCursorsTests
{
    [Fact]
    public void Feed_ShouldRoundTrip_AndBelongToItsContainer()
    {
        var container = Guid.NewGuid();
        var cursor = SubjectCursors.Feed(container, 987_654_321UL, 42);

        SubjectCursors.TryFeed(container, cursor, out var transaction, out var row).Should().BeTrue();
        (transaction, row).Should().Be((987_654_321UL, 42L));
        SubjectCursors.TryFeed(Guid.NewGuid(), cursor, out _, out _).Should().BeFalse();
        SubjectCursors.TryFeed(container, null, out transaction, out row).Should().BeTrue();
        (transaction, row).Should().Be((0UL, 0L), "no cursor starts over");
    }

    [Theory]
    [InlineData("not-a-cursor")]
    [InlineData("AAAA")]
    public void Feed_ShouldRefuseAMalformedCursor(string cursor) =>
        SubjectCursors.TryFeed(Guid.NewGuid(), cursor, out _, out _).Should().BeFalse();

    [Fact]
    public void Feed_ShouldRefuseANegativeRowOrAnOverlongCursor()
    {
        var container = Guid.NewGuid();
        var negative = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{container:N}:1:-1"));

        SubjectCursors.TryFeed(container, negative, out _, out _).Should().BeFalse();
        SubjectCursors.TryFeed(container, new string('A', 600), out _, out _).Should().BeFalse();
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
        SubjectCursors.TryPosts(subject, "", out key, out _).Should().BeTrue();
        key.Should().BeNull();
    }
}
