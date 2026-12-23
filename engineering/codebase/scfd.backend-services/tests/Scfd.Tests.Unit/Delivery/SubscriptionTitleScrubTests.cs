using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

namespace Scfd.Tests.Unit.Delivery;

/// <summary>The title scrub the selector diff and the <c>subscriptions preview</c> verb share.</summary>
public sealed class SubscriptionTitleScrubTests
{
    [Theory]
    [InlineData("  Fashion Week 2026, 12.12.2026  ", "Fashion Week 2026, 12.12.2026")]
    [InlineData("Call +998 90 123 45 67 today", "Call … today")]
    [InlineData("Write info@fw.uz or @fashion_uz", "Write … or …")]
    [InlineData("Join t.me/fashionweek now", "Join … now")]
    [InlineData("WA.ME/998901234567", "…")]
    [InlineData("Дизайнеры, звоните 998901234567", "Дизайнеры, звоните …")]
    [InlineData("Hall 4, 2000-2500 seats", "Hall 4, 2000-2500 seats")]
    public void Clean_ShouldReplaceContacts_AndKeepTheRest(string title, string expected)
    {
        SubscriptionOperationsBroker.Clean(title).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Clean_ShouldReturnNull_WhenTheTitleIsBlank(string? title)
    {
        SubscriptionOperationsBroker.Clean(title).Should().BeNull();
    }

    [Fact]
    public void Clean_ShouldCutAt140Characters_WithoutSplittingASurrogatePair()
    {
        SubscriptionOperationsBroker.Clean(new string('x', 300)).Should().Be(new string('x', 140));
        SubscriptionOperationsBroker.Clean(new string('x', 139) + "\U0001F600 more").Should().Be(new string('x', 139));
    }
}
