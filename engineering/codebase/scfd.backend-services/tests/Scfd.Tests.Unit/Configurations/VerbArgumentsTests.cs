using System.Globalization;
using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Scfd.Api.Configurations;
using Scfd.Api.Subscriptions.Models;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Validators;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>Checks how every host verb reads <c>--since</c>.</summary>
public sealed class VerbArgumentsTests
{
    [Theory]
    // A date alone starts at midnight in Tashkent, five hours ahead of UTC.
    [InlineData("2026-11-21", "2026-11-20T19:00:00Z")]
    [InlineData(" 2026-11-21 ", "2026-11-20T19:00:00Z")]
    [InlineData("2026/11/21", "2026-11-20T19:00:00Z")]
    [InlineData("0001-01-01", "0001-01-01T00:00:00Z")]
    // A time stays as written: its own offset, or UTC with none.
    [InlineData("2026-11-21T00:00:00", "2026-11-21T00:00:00Z")]
    [InlineData("2026-11-21 10:30", "2026-11-21T10:30:00Z")]
    [InlineData("2026-11-21T10:30:00Z", "2026-11-21T10:30:00Z")]
    [InlineData("2026-11-21T10:30:00+05:00", "2026-11-21T05:30:00Z")]
    public void Since_ShouldReadADateAsTashkentMidnight_WhenItNamesNoTime(string written, string instant)
    {
        var expected = DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);

        VerbArguments.TrySince(new Dictionary<string, string?> { ["since"] = written }, out var since).Should().BeTrue();
        SubscriptionsRequest.TryParse(["preview", "--subscription", "a", "--since", written], out var request, out _).Should().BeTrue();

        since.Should().Be(expected);
        since!.Value.Offset.Should().Be(TimeSpan.Zero, "the store takes UTC");
        request.Since.Should().Be(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(23)]
    public void Since_ShouldOpenAReportWindow_WhenItNamesTodayAtAnyHourInTashkent(int hour)
    {
        var now = new DateTimeOffset(2026, 11, 21, hour, 30, 0, TimeSpan.FromHours(5));
        var validator = new PostReportWindowValidator(new UtcClock(new FakeTimeProvider(now)));

        VerbArguments.TrySince(new Dictionary<string, string?> { ["since"] = "2026-11-21" }, out var since).Should().BeTrue();

        validator.Validate(new PostReportWindow(since)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("yesterday")]
    [InlineData("2026-13-01")]
    [InlineData("2026-02-30")]
    public void Since_ShouldRefuseTheArgument_WhenItIsNoDate(string written)
    {
        VerbArguments.TrySince(new Dictionary<string, string?> { ["since"] = written }, out _).Should().BeFalse();
        SubscriptionsRequest.TryParse(["preview", "--subscription", "a", "--since", written], out _, out var problem).Should().BeFalse();

        problem.Should().Be("--since is not a date.");
    }
}
