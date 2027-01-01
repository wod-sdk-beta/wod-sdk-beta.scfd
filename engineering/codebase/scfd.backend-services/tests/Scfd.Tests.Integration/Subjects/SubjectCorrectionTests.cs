using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using static Scfd.Tests.Integration.Subjects.SubjectsHost;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>What an event shows after its posts were corrected: the runs, places and statuses they state now.</summary>
public sealed class SubjectCorrectionTests
{
    private const string Fair = "Navoi Book Fair";

    /// <summary>Holds the runs <see cref="MonthlyAsync"/> announces.</summary>
    private const string Months = "2026-12-20 scheduled - [], 2027-01-20 scheduled - []";

    [Theory]
    [InlineData("Old Hall", "New Hall", "scheduled", "2026-12-27 scheduled New Hall [dates,place]", "dates+place")]
    [InlineData(null, "New Hall", "scheduled", "2026-12-27 scheduled New Hall [dates,place]", "dates+place")]
    [InlineData("Old Hall", null, "scheduled", "2026-12-27 scheduled - [dates,place]", "dates+place")]
    [InlineData("Old Hall", "Old Hall", "postponed", "2026-12-27 postponed Old Hall [dates,status]", "dates+status")]
    public async Task CorrectedPost_ShouldTakeItsPlaceAndStatusAlong_WhenItMovesItsRun(
        string? oldVenue,
        string? newVenue,
        string status,
        string runs,
        string updates)
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: oldVenue));

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-27")], venue: newVenue, status: status));

        (await RunsAsync(host)).Should().Be(runs);
        (await FeedAsync(host)).Should().Be($"created, added 2026-12-20, updated 2026-12-27 {updates}");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("2026-12-20", "2026-12-22", "New Hall", "scheduled", "2026-12-20/2026-12-22 scheduled New Hall [place]")]
    [InlineData("2026-12-20", "2026-12-22", "Old Hall", "cancelled", "2026-12-20/2026-12-22 cancelled Old Hall [status]")]
    [InlineData("2026-12-20", "2026-12-24", "Old Hall", "scheduled", "2026-12-20/2026-12-24 scheduled Old Hall [dates]")]
    [InlineData("2026-12-21", "2026-12-22", "Old Hall", "scheduled", "2026-12-21/2026-12-22 scheduled Old Hall [dates]")]
    public async Task CorrectedPost_ShouldChangeItsRun_WhenTheNewDatesStillOverlapTheOldOnes(
        string starts,
        string ends,
        string venue,
        string status,
        string runs)
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20", "2026-12-22")], venue: "Old Hall"));
        await host.EventAsync("copy", Event(Fair, null, [Run("2026-12-20", "2026-12-22")], venue: "Old Hall"));

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run(starts, ends)], venue: venue, status: status));

        (await RunsAsync(host)).Should().Be(runs, "the newest correction wins over a copy of the old text");
        (await FeedAsync(host)).Should().EndWith(", updated " + runs[..10] + " " + runs.Split('[', ']')[1]);
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldLeaveNoRunNobodyStates_WhenAnotherPostAlreadyStatesTheNewDate()
    {
        await using var host = await StartAsync();
        var (first, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        var (second, _) = await host.EventAsync("copy", Event(Fair, null, [Run("2026-12-20")]));

        await CorrectAsync(host, first, "fair", Event(Fair, null, [Run("2026-12-27")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [], 2026-12-27 scheduled - []", "the copy still states the 20th");

        await CorrectAsync(host, second, "copy", Event(Fair, null, [Run("2026-12-27")]));

        (await RunsAsync(host)).Should().Be("2026-12-27 scheduled - []");
        (await FeedAsync(host)).Should().Be("created, added 2026-12-20, added 2026-12-27, removed 2026-12-20");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Rerun_ShouldMoveASecondRun_WhenTheSameTextGetsACorrectedAnswer()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20"), Run("2027-01-10")]));

        await RerunAsync(host, post, Event(Fair, null, [Run("2026-12-20"), Run("2027-01-17")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [], 2027-01-17 scheduled - [dates]");

        await RerunAsync(host, post, Event(Fair, null, [Run("2026-12-20")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - []");
        (await FeedAsync(host)).Should().Be("created, added 2026-12-20, added 2027-01-10, updated 2027-01-17 dates, removed 2027-01-17");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Rerun_ShouldDropThePlace_WhenNoPostStatesItAnyMore()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));

        await RerunAsync(host, post, Event(Fair, null, [Run("2026-12-27")]));

        (await RunsAsync(host)).Should().Be("2026-12-27 scheduled - [dates,place]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Replay_ShouldRecordNothing_WhenAPlaceUpdateNamesNoVenue()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));

        await host.EventAsync("moved", Event(Fair, null, role: "update", changes: ["place"]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled Old Hall []");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Rerun_ShouldRecordNothing_WhenAPlaceUpdateLeavesPartsOut()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        string moved = Event(Fair, null, role: "update", changes: ["place"], city: null, venue: "New Hall");
        var (mover, _) = await host.EventAsync("moved", moved);
        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled New Hall [facts.place,place]");

        for (int round = 0; round < 2; round++)
        {
            (await host.Subjects().ResolveAsync(post)).ValueOrThrow();
            await CorrectAsync(host, mover, "moved", moved);
        }

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled New Hall [facts.place,place]", "the update says the same in every text");
        (await host.ScalarAsync<string>("SELECT facts->'place'->>'city' FROM scfd.subjects")).Should().Be("Tashkent");
    }

    [Fact]
    public async Task Replay_ShouldNotTakeANewerRunsPlace_WhenAPlaceUpdateNamesNoDate()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        await host.EventAsync("place", Event(Fair, null, role: "update", changes: ["place"], venue: "New Hall"));
        await host.EventAsync("later", Event(Fair, null, [Run("2027-01-10")], venue: "Third Hall"));

        await CorrectAsync(host, post, "fair", Event(Fair, null, role: "mention"));

        (await RunsAsync(host)).Should().Be("2027-01-10 scheduled Third Hall []");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldReturnToTheFirstDate_WhenThePostTakesItsCorrectionBack()
    {
        await using var host = await StartAsync();
        string first = Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall");
        var (post, created) = await host.EventAsync("fair", first);

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-27")], venue: "New Hall"));
        var back = await CorrectAsync(host, post, "fair", first);

        back.OccurrenceId.Should().Be(created.OccurrenceId!.Value);
        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled Old Hall [dates,place,dates,place]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldWithdrawTheRun_WhenThePostNoLongerStatesItsDate()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2025-12-20"), Run("2026-12-20")]));
        await host.EventAsync("talk", Event(Fair, null, role: "mention"));

        // A time of day alone names no day.
        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("18:00", precision: "minute")]));

        (await RunsAsync(host)).Should().Be("2025-12-20 scheduled - []", "last year's run took place");
        (await FeedAsync(host)).Should().EndWith(", removed 2026-12-20");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldMoveTheRun_WhenOthersNameOnlyItsMonthOrNoDate()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        await host.EventAsync("month", Event(Fair, null, [Run("2026-12", precision: "month")]));
        await host.EventAsync("price", Event(Fair, null, role: "update", changes: ["price"]));

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-27")]));

        (await RunsAsync(host)).Should().Be("2026-12-27 scheduled - [dates]");
        await ReplayAsync(host);

        await CorrectAsync(host, post, "fair", Event(Fair, null));

        (await RunsAsync(host)).Should().Be("2026-12-01 scheduled - [dates,dates]", "only the month is still stated");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Update_ShouldOutlastARepeatOfTheOldDate_AndGiveWayWhenItIsTakenBack()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        var (mover, _) = await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates", "place", "status"],
            relationStatus: "postponed", venue: "New Hall"));

        (await RunsAsync(host)).Should().Be("2026-12-27 postponed New Hall [dates,facts.place,status,place]");
        await ReplayAsync(host);

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        await host.EventAsync("late", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));

        (await RunsAsync(host)).Should().Be("2026-12-27 postponed New Hall [dates,facts.place,status,place]", "both posts repeat what the update overtook");

        await CorrectAsync(host, mover, "moved", Event(Fair, null, role: "update", changes: ["price"]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled Old Hall [dates,facts.place,status,place,dates,status,place]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Update_ShouldNotUndoALaterOne_WhenItIsResolvedAgain()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        await host.EventAsync("first", Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates"]));
        await host.EventAsync("second", Event(Fair, null, [Run("2027-01-05")], role: "update", changes: ["dates"]));

        (await RunsAsync(host)).Should().Be("2027-01-05 scheduled - [dates,dates]");
        await ReplayAsync(host);

        await host.EventAsync("back", Event(Fair, null, [Run("2026-12-20")], role: "update", changes: ["dates"]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [dates,dates,dates]", "a new update may return to an earlier date");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("2026-12-27", null, "2026-12-27 postponed - [dates,status], 2027-01-10 scheduled - []")]
    [InlineData("2026-12-27", "2027-01-10", "2026-12-27 postponed - [dates,status], 2027-01-10 scheduled - []")]
    [InlineData("2026-12-20", "2026-12-27", "2026-12-27 postponed - [dates,status], 2027-01-10 scheduled - []")]
    [InlineData("2026-12-20", "2027-01-17", "2026-12-20 scheduled - [], 2027-01-17 postponed - [dates,status]")]
    [InlineData("2027-01-03", "2027-01-10", "2027-01-03 postponed - [dates,status], 2027-01-10 scheduled - []")]
    public async Task Update_ShouldMoveOneOfTwoRuns(
        string first,
        string? second,
        string runs)
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20"), Run("2027-01-10")]));

        await host.EventAsync("moved", Event(Fair, null, second is null ? [Run(first)] : [Run(first), Run(second)], role: "update",
            changes: ["dates", "status"], relationStatus: "postponed", status: "postponed"));

        (await RunsAsync(host)).Should().Be(runs);
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Update_ShouldPlaceEveryRunItNames_WhenItMovesOneOfThem()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20"), Run("2027-01-10")], venue: "Old Hall"));

        await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-20"), Run("2027-01-17")], role: "update", changes: ["dates", "place"],
            venue: "New Hall"));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled New Hall [place], 2027-01-17 scheduled New Hall [dates,facts.place,place]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Replay_ShouldStayWithItsRun_WhenItsOldDateGetsARunOfItsOwn()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        await host.EventAsync("late", Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates", "status"], relationStatus: "postponed"));
        var (post, _) = await host.EventAsync("later", Event(Fair, null, [Run("2027-01-03")], role: "update", changes: ["dates"]));

        await CorrectAsync(host, post, "later", Event(Fair, null, [Run("2026-12-27"), Run("2027-01-03")], role: "update", changes: ["dates"]));

        (await RunsAsync(host)).Should().Be("2026-12-27 postponed - [status], 2027-01-03 postponed - [dates,status,dates]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldBringARunBack_WhenTheUpdateThatMovedItIsTakenBack()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        var (mover, _) = await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates"]));
        await host.EventAsync("both", Event(Fair, null, [Run("2026-12-20"), Run("2026-12-27")]));

        (await RunsAsync(host)).Should().Be("2026-12-27 scheduled - [dates]");

        await CorrectAsync(host, mover, "moved", Event(Fair, null, role: "mention"));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [], 2026-12-27 scheduled - [dates]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldLeaveTheOldPlaceBehind_WhenTheMovedRunBecomesItsOwn()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2027-01-02")], venue: "Old Hall"));
        var (mover, _) = await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-19")], role: "update", changes: ["dates"]));

        await CorrectAsync(host, mover, "moved", Event(Fair, null, [Run("2026-12-19")]));

        (await RunsAsync(host)).Should().Be("2026-12-19 scheduled - [dates,place], 2027-01-02 scheduled Old Hall []");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldKeepEachRunItsOwn_WhenTwoStartOnTheSameDay()
    {
        await using var host = await StartAsync();
        await host.EventAsync("day", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        var (post, _) = await host.EventAsync("next", Event(Fair, null, [Run("2026-12-21")], venue: "New Hall", status: "postponed"));

        await CorrectAsync(host, post, "next", Event(Fair, null, [Run("2026-12-20", "2026-12-21")], venue: "New Hall", status: "postponed"));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled Old Hall [], 2026-12-20/2026-12-21 postponed New Hall [dates]");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("2026-12-21", ", removed 2026-12-21")]
    [InlineData("2026-12-22", ", removed 2026-12-21, removed 2026-12-22")]
    public async Task Correction_ShouldLeaveOneRun_WhenSeveralDaysBecomeOneSpan(string last, string removed)
    {
        await using var host = await StartAsync();
        object[] days = [.. new[] { "2026-12-20", "2026-12-21", "2026-12-22" }.Where(day => string.CompareOrdinal(day, last) <= 0).Select(day => Run(day))];
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, days, venue: "Old Hall"));

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-20", last)], venue: "Old Hall"));
        await host.EventAsync("copy", Event(Fair, null, [Run("2026-12-20", last)], venue: "Old Hall"));

        (await RunsAsync(host)).Should().Be($"2026-12-20/{last} scheduled Old Hall [dates]");
        (await FeedAsync(host)).Should().EndWith(", updated 2026-12-20 dates" + removed);
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(null, null, "2026-12-01 scheduled New Hall [facts.place]")]
    [InlineData("2027-02-10", null, "2026-12-01 scheduled New Hall [dates,facts.place,place]")]
    [InlineData("2027-02-10", "postponed", "2026-12-01 postponed New Hall [dates,facts.place,status,place]")]
    public async Task Update_ShouldLeaveARunThatPassed_WhenItNamesOnlyTheNewDate(
        string? ahead,
        string? status,
        string moved)
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, ahead is null ? [Run("2026-10-10")] : [Run("2026-10-10"), Run(ahead)], venue: "Old Hall"));

        await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-01")], role: "update", changes: ["dates", "place"],
            relationStatus: status, venue: "New Hall"));

        (await RunsAsync(host)).Should().Be($"2026-10-10 scheduled Old Hall [], {moved}");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Postponement_ShouldMoveOnlyTheNearestRunThatPassed_WhenNoneIsAhead()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-09-01"), Run("2026-10-10")], venue: "Old Hall"));

        await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-27"), Run("2026-12-30")], role: "update", changes: ["dates", "status"],
            relationStatus: "postponed"));

        (await RunsAsync(host)).Should().Be("2026-09-01 scheduled Old Hall [], 2026-12-27 postponed Old Hall [dates,status], 2026-12-30 postponed - []");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Postponement_ShouldGiveARunThatPassedBack_WhileItIsMergedAway()
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-10-10")], venue: "Old Hall"));
        var (post, _) = await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates", "status"],
            relationStatus: "postponed"));

        var merge = await MergeAwayAsync(host, post);

        (await RunsAsync(host)).Should().Be("2026-10-10 scheduled Old Hall [dates,status,dates,status]");

        await UnmergeAsync(host, merge);

        (await RunsAsync(host)).Should().Be("2026-12-27 postponed Old Hall [dates,status,dates,status,dates,status]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Replay_ShouldLeaveARunThatPassed_WhenNoPostStatesItsExactDatesAnyMore()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-11-25", "2026-11-26")], venue: "Old Hall"));
        await host.EventAsync("first-day", Event(Fair, null, [Run("2026-11-25")], venue: "Old Hall"));
        host.Clock.Advance(TimeSpan.FromDays(14));

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));

        (await RunsAsync(host)).Should().Be("2026-11-25/2026-11-26 scheduled Old Hall [], 2026-12-20 scheduled Old Hall []");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Update_ShouldNotPutAnEstimate_OverADateAnotherPostStates()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-20", "2026-12-21")], role: "update", venue: "Old Hall"));
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));

        await CorrectAsync(host, post, "moved", Event(Fair, null, [Run("2026-12-25", certainty: "estimated")], role: "update", changes: ["dates"],
            venue: "Old Hall"));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled Old Hall [dates]");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("status", "cancelled", "2026-10-10 scheduled Old Hall []")]
    [InlineData("status", "postponed", "2026-10-10 scheduled Old Hall []")]
    [InlineData("place", null, "2026-10-10 scheduled Old Hall []")]
    public async Task Update_ShouldChangeNothing_WhenItNamesNoDateAndEveryRunPassed(
        string change,
        string? status,
        string runs)
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-10-10")], venue: "Old Hall"));
        string feed = await FeedAsync(host);

        await host.EventAsync("late", Event(Fair, null, role: "update", changes: [change], relationStatus: status, venue: "New Hall"));

        (await RunsAsync(host)).Should().Be(runs);
        (await FeedAsync(host)).Should().Be(feed);
        (await host.ScalarAsync<string>("SELECT facts->'place'->>'venue' FROM scfd.subjects")).Should().Be("Old Hall");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Cancellation_ShouldReachTheNearestRunAhead_WhenItNamesNoDate()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-10-10"), Run("2026-12-20"), Run("2027-02-10")]));

        var (first, _) = await host.EventAsync("off", Cancelled([]));
        await host.EventAsync("copy", Cancelled([]));

        const string Runs = "2026-10-10 scheduled - [], 2026-12-20 cancelled - [status], 2027-02-10 scheduled - []";
        (await RunsAsync(host)).Should().Be(Runs, "a second post repeats the news of the same run");

        host.Clock.SetUtcNow(new DateTimeOffset(2027, 1, 5, 9, 0, 0, TimeSpan.Zero));
        await CorrectAsync(host, first, "off", Cancelled([]));

        (await RunsAsync(host)).Should().Be(Runs, "its run has passed since, and the next one is another");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Cancellation_ShouldReachARunThatPassed_WhenItStatesItsDate()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-10-10"), Run("2026-12-20")]));

        await host.EventAsync("off", Cancelled([Run("2026-10-10")]));

        (await RunsAsync(host)).Should().Be("2026-10-10 cancelled - [status], 2026-12-20 scheduled - []");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("postponed", "2027-02-20", "2027-02-20 postponed - [predicted,status]", "dates+status")]
    [InlineData("postponed", "2027-02-25", "2027-02-25 postponed - [predicted,status]", "dates+status")]
    [InlineData("cancelled", "2027-02-22", "2027-02-22 cancelled - [predicted,status]", "dates+status")]
    [InlineData(null, "2027-02-20", "2027-02-20 scheduled - [predicted]", "dates")]
    public async Task Update_ShouldMakeThePredictedRunReal_WhenItNamesItsDate(
        string? status,
        string day,
        string run,
        string updates)
    {
        await using var host = await StartAsync();
        await MonthlyAsync(host);

        await host.EventAsync("update", Event(Fair, null, [Run(day)], role: "update",
            changes: status == "cancelled" ? ["status"] : ["dates", "status"], relationStatus: status));

        (await RunsAsync(host)).Should().Be($"{Months}, {run}");
        (await FeedAsync(host)).Should().EndWith($", confirmed {day} {updates}");
        await ReplayAsync(host);
        host.Clock.SetUtcNow(new DateTimeOffset(2027, 3, 5, 9, 0, 0, TimeSpan.Zero));
        await RollAsync(host);
        (await RunsAsync(host)).Should().Be($"{Months}, {run}", "it is a run of its own once its day has passed");
    }

    [Theory]
    [InlineData("2027-02-20", "2027-03-05")]
    [InlineData("2027-03-05", "2027-02-20")]
    public async Task Update_ShouldMoveOnlyThePredictedRun_WhenItMovesARunOffItsDate(string first, string second)
    {
        await using var host = await StartAsync();
        await MonthlyAsync(host);

        await host.EventAsync("moved", Event(Fair, null, [Run(first), Run(second)], role: "update", changes: ["dates"]));

        (await RunsAsync(host)).Should().Be($"{Months}, 2027-03-05 scheduled - [predicted,dates]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Update_ShouldMoveOnlyThePredictedRun_WhenItIsAnsweredAfterALaterPost()
    {
        await using var host = await StartAsync();
        await MonthlyAsync(host);
        var moved = await SavePostAsync(host, "moved", null);
        await host.EventAsync("news", Event(Fair, null, [Run("2027-01-20")]));

        await AnswerAsync(host, moved, Event(Fair, null, [Run("2027-02-20"), Run("2027-03-05")], role: "update", changes: ["dates"]));

        (await RunsAsync(host)).Should().Be($"{Months}, 2027-03-05 scheduled - [predicted,dates]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Update_ShouldKeepItsDate_WhenItSharesOnlyTheEditionWithAPredictedRun()
    {
        await using var host = await StartAsync();
        await host.EventAsync("2025", Event(Fair, null, [Run("2025-12-20")]));
        await host.EventAsync("2026", Event(Fair, null, [Run("2026-12-20")]));

        await host.EventAsync("moved", Event(Fair, null, [Run("2027-06-05")], role: "update", changes: ["dates"], editionLabel: "2027"));

        (await RunsAsync(host)).Should().Be("2025-12-20 scheduled - [], 2026-12-20 scheduled - [], 2027-06-05 scheduled - []");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Replay_ShouldLeaveThePredictedRunAGuess_WhenTheDayItStatesNearItHasPassed()
    {
        await using var host = await StartAsync();
        await host.EventAsync("december", Event(Fair, null, [Run("2026-12-20")]));
        var (post, _) = await host.EventAsync("february", Event(Fair, null, [Run("2027-02-18")]));
        await host.EventAsync("moved", Event(Fair, null, [Run("2027-01-20")], role: "update", changes: ["dates"]));
        host.Clock.SetUtcNow(new DateTimeOffset(2027, 2, 19, 9, 0, 0, TimeSpan.Zero));

        (await host.Subjects().ResolveAsync(post)).ValueOrThrow();

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [], 2027-01-20 scheduled - [dates]");
    }

    [Theory]
    [InlineData("2026-12-20", "2026-12-21", "2026-12-21", "2026-12-24")]
    [InlineData("2026-12-21", "2026-12-24", "2026-12-20", "2026-12-21")]
    public async Task Announcement_ShouldKeepEveryDay_WhenItsStatedDatesOverlap(
        string starts,
        string ends,
        string nextStarts,
        string nextEnds)
    {
        await using var host = await StartAsync();

        await host.EventAsync("fair", Event(Fair, null, [Run(starts, ends), Run(nextStarts, nextEnds)]));

        (await RunsAsync(host)).Should().Be("2026-12-20/2026-12-24 scheduled - []");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(false, "2026-12-20/2026-12-22 scheduled Old Hall [dates]")]
    [InlineData(true, "2026-12-20/2026-12-22 scheduled Old Hall []")]
    public async Task Announcements_ShouldShareOneRunOnTheDaysThatEndLast_WhenTheirDaysShareADay(bool isLongerFirst, string runs)
    {
        await using var host = await StartAsync();
        string day = Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"), days = Event(Fair, null, [Run("2026-12-20", "2026-12-22")], venue: "Old Hall");

        await host.EventAsync("first", isLongerFirst ? days : day);
        await host.EventAsync("second", isLongerFirst ? day : days);

        (await RunsAsync(host)).Should().Be(runs);
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Announcement_ShouldStillHaveItsRun_WhenTheShorterDaysOfAnotherPostHavePassed()
    {
        await using var host = await StartAsync();
        var (day, _) = await host.EventAsync("day", Event(Fair, null, [Run("2026-12-21")], venue: "New Hall", status: "postponed"));
        await host.EventAsync("days", Event(Fair, null, [Run("2026-12-21", "2026-12-22")], venue: "Old Hall"));
        host.Clock.Advance(TimeSpan.FromDays(33));

        await MergeAwayAsync(host, day);

        (await RunsAsync(host)).Should().StartWith("2026-12-21/2026-12-22 scheduled Old Hall [").And.NotContain(", ");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Announcement_ShouldLengthenARunThatPassed_WhenItsOwnDaysStillGoOn()
    {
        await using var host = await StartAsync();
        await host.EventAsync("day", Event(Fair, null, [Run("2026-12-21")], venue: "Old Hall"));
        host.Clock.Advance(TimeSpan.FromDays(33));

        await host.EventAsync("days", Event(Fair, null, [Run("2026-12-21", "2026-12-23")], venue: "Old Hall"));

        (await RunsAsync(host)).Should().Be("2026-12-21/2026-12-23 scheduled Old Hall [dates]");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Announcement_ShouldKeepAnEstimatedDay_ApartFromAnotherDateItStates(bool isEstimateFirst)
    {
        await using var host = await StartAsync();
        object stated = Run("2026-11-25"), estimated = Run("2026-11-29", certainty: "estimated");

        await host.EventAsync("fair", Event(Fair, null, isEstimateFirst ? [estimated, stated] : [stated, estimated]));

        (await RunsAsync(host)).Should().Be("2026-11-25 scheduled - [], 2026-11-29 scheduled - []");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("announcement")]
    [InlineData("update")]
    public async Task Replay_ShouldAddNoRun_WhenItsDayPassedWhileAnotherPostHadItsRunElsewhere(string role)
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-02")], role: role,
            changes: role == "update" ? ["dates"] : null));
        var (mover, _) = await host.EventAsync("news", Event(Fair, null, [Run("2026-12-30")], role: "update", changes: ["dates"]));
        await host.EventAsync("later", Event(Fair, null, [Run("2026-12-30")]));
        host.Clock.Advance(TimeSpan.FromDays(16));
        await MergeAwayAsync(host, mover);
        string runs = await RunsAsync(host), feed = await FeedAsync(host);
        var bound = (await host.Subjects().ResolveAsync(post)).ValueOrThrow().Outcomes.Single().OccurrenceId;

        (await RunsAsync(host)).Should().Be(runs);
        (await FeedAsync(host)).Should().Be(feed);
        bound.Should().Be(await host.ScalarAsync<Guid>("SELECT id FROM scfd.subject_occurrences WHERE NOT is_predicted"), "it stays with its run");
    }

    [Theory]
    [InlineData("status", "cancelled", null, "2026-12-20 cancelled Old Hall [status]")]
    [InlineData("status", "cancelled", "2026-12-20", "2026-12-20 cancelled Old Hall [place]")]
    [InlineData("status", "postponed", "2027-01-10", "2027-01-10 postponed Old Hall [dates,place]")]
    [InlineData("dates", null, "2027-01-10", "2027-01-10 scheduled Old Hall [dates,place]")]
    [InlineData("place", null, null, "2026-12-20 scheduled New Hall [facts.place,place]")]
    public async Task Update_ShouldReachItsRun_WhenItIsAnsweredBeforeTheAnnouncement(
        string change,
        string? status,
        string? date,
        string runs)
    {
        await using var host = await StartAsync();
        var announced = await SavePostAsync(host, "fair", null);
        var update = await SavePostAsync(host, "news", null);

        await AnswerAsync(host, update, Event(Fair, null, date is null ? [] : [Run(date)], role: "update", changes: [change], relationStatus: status,
            venue: change == "place" ? "New Hall" : null));
        await AnswerAsync(host, announced, Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));

        (await RunsAsync(host)).Should().Be(runs, "the update was posted after the announcement");
        (await host.ScalarAsync<string>("SELECT facts->'place'->>'venue' FROM scfd.subjects")).Should().Be(change == "place" ? "New Hall" : "Old Hall");
        (await host.ScalarAsync<long>("SELECT count(DISTINCT occurrence_id) FROM scfd.subject_relations WHERE occurrence_id IS NOT NULL")).Should().Be(1);
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Update_ShouldNeverReachARunAnnouncedAfterIt(bool isAnsweredFirst)
    {
        await using var host = await StartAsync();
        var update = await SavePostAsync(host, "news", null);
        var announced = await SavePostAsync(host, "fair", null);
        var answers = new List<(Guid Post, string Answer)>
        {
            (update, Event(Fair, null, role: "update", changes: ["status"], relationStatus: "cancelled")),
            (announced, Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall")),
        };
        if (!isAnsweredFirst)
            answers.Reverse();

        foreach (var (post, answer) in answers)
            await AnswerAsync(host, post, answer);

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled Old Hall []");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("2026-11-10", "2026-11-18", "cancelled")]
    [InlineData("2026-11-18", "2026-11-10", "scheduled")]
    public async Task Update_ShouldFollowTheDatesOfThePosts_NotTheirCollection(
        string announced,
        string updated,
        string status)
    {
        await using var host = await StartAsync();
        var update = await SavePostAsync(host, "news", updated);
        var announcement = await SavePostAsync(host, "fair", announced);

        await AnswerAsync(host, update, Event(Fair, null, role: "update", changes: ["status"], relationStatus: "cancelled"));
        await AnswerAsync(host, announcement, Event(Fair, null, [Run("2026-12-20")]));

        (await RunsAsync(host)).Should().StartWith($"2026-12-20 {status} - [");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Rerun_ShouldChangeTheRun_WhenALaterPostRepeatsTheOldPlace()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.EventAsync("copy", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));

        await RerunAsync(host, post, Event(Fair, null, [Run("2026-12-20")], venue: "New Hall"));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled New Hall [place]", "the post that spoke first says so now");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("scheduled")]
    [InlineData("cancelled")]
    public async Task Announcement_ShouldGetItsOwnRun_WhenTheRunOnceOnItsDateHasPassed(string status)
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        await host.EventAsync("news", Event(Fair, null, [Run("2026-12-01", "2026-12-03")], role: "update", changes: ["dates"]));
        host.Clock.Advance(TimeSpan.FromDays(19));

        await host.EventAsync("again", Event(Fair, null, [Run("2026-12-20")], venue: "New Hall", status: status));

        (await RunsAsync(host)).Should().Be($"2026-12-01/2026-12-03 scheduled Old Hall [dates], 2026-12-20 {status} New Hall []");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(true, "2026-12-03 scheduled Old Hall [dates]")]
    [InlineData(false, "2026-12-03 scheduled Old Hall [dates], 2026-12-20 scheduled - []")]
    public async Task Replay_ShouldAddNoRun_WhenItsDateWasMovedAndBothDaysPassed(bool isMergedAway, string runs)
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-02")], venue: "Old Hall"));
        var (update, _) = await host.EventAsync("news", Event(Fair, null, [Run("2026-12-03")], role: "update", changes: ["dates"]));
        host.Clock.Advance(TimeSpan.FromDays(16));
        if (isMergedAway)
            await MergeAwayAsync(host, update);
        else
            await CorrectAsync(host, update, "news", Event(Fair, null, [Run("2026-12-20")]));
        string feed = await FeedAsync(host);

        (await host.Subjects().ResolveAsync(post)).ValueOrThrow();

        (await RunsAsync(host)).Should().Be(runs);
        (await FeedAsync(host)).Should().Be(feed);
    }

    [Fact]
    public async Task DailyPass_ShouldGiveADateItsRunBack_HoweverLateItComes()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        var (update, _) = await host.EventAsync("news", Event(Fair, null, [Run("2026-12-01", "2026-12-03")], role: "update", changes: ["dates"]));
        host.Clock.Advance(TimeSpan.FromDays(15));
        (await host.Posts.MergeAsync(await host.PostAsync("survivor", "About nothing."), update)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromDays(15));

        (await RollAsync(host)).Should().Be(1);

        (await RunsAsync(host)).Should().Be("2026-12-01/2026-12-03 scheduled Old Hall [dates], 2026-12-20 scheduled Old Hall []");
        (await StaleAsync(host)).Should().BeEmpty();
        await ReplayAsync(host);
    }

    [Fact]
    public async Task DailyPass_ShouldCheckAnEventOnce_WhenThePostThatWentChangedNothing()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        var (copy, _) = await host.EventAsync("copy", Event(Fair, null, [Run("2026-12-20")]));
        (await host.Posts.MergeAsync(await host.PostAsync("survivor", "About nothing."), copy)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));
        (await StaleAsync(host)).Should().ContainSingle();

        (await RollAsync(host)).Should().Be(0);

        (await StaleAsync(host)).Should().BeEmpty("the event is settled without the post");
    }

    [Fact]
    public async Task SubjectMerge_ShouldSettleTheEvent_WhenAPostOfItWentBefore()
    {
        await using var host = await StartAsync();
        var (_, fair) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        var (gone, _) = await host.EventAsync("news", Event(Fair, null, [Run("2027-01-10")]));
        var (_, other) = await host.EventAsync("expo", Event("Samarkand Silk Expo", null, [Run("2026-12-20")]));
        (await host.Posts.MergeAsync(await host.PostAsync("survivor", "About nothing."), gone)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));

        (await host.Subjects().MergeAsync(other.SubjectId!.Value, fair.SubjectId!.Value)).ValueOrThrow();

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [merged]");
        (await StaleAsync(host)).Should().BeEmpty();
    }

    [Fact]
    public async Task PostTaggedNeither_ShouldTakeItsOfferOffItsListing()
    {
        await using var host = await StartAsync();
        var posts = new List<Guid>();
        foreach (var (key, price) in new[] { ("one", 500m), ("two", 550m) })
        {
            posts.Add(await host.PostAsync(key, $"A flat {key}.", author: key));
            await host.ExtractAsync(posts[^1], "extract-listing", Listing(price), "real-estate/apartments");
            (await host.Subjects().ResolveAsync(posts[^1])).ValueOrThrow();
        }
        const string spread = "SELECT string_agg((s->>'min') || '-' || (s->>'max') || ':' || (s->>'offers'),',') FROM scfd.subjects,jsonb_array_elements(facts->'priceSpread') s";
        (await host.ScalarAsync<string>(spread)).Should().Be("500-550:2");
        await host.ExecuteAsync("UPDATE scfd.post_tags SET subject_type='none' WHERE post_id=@post", ("post", posts[1]));

        var left = (await host.Subjects().ResolveAsync(posts[1])).ValueOrThrow().Outcomes.Single();

        (left.UseCase, left.Outcome).Should().Be(("extract-listing", "left"));
        (await host.ScalarAsync<string>(spread)).Should().Be("500-500:1");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations")).Should().Be(1);
        (await host.ScalarAsync<string>("SELECT type FROM scfd.subject_events ORDER BY id DESC LIMIT 1")).Should().Be("subject.updated");
    }

    [Fact]
    public async Task Unmerge_ShouldGiveTheEventItsRunBack()
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));

        var merge = await MergeAwayAsync(host, post);
        (await RunsAsync(host)).Should().BeEmpty("no live post states the run");
        await UnmergeAsync(host, merge);

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled Old Hall []");
        (await FeedAsync(host)).Should().Be("created, added 2026-12-20, removed 2026-12-20, added 2026-12-20");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData("dates", null, "2026-12-27", "2026-12-20 scheduled Old Hall [dates,dates]", "2026-12-27 scheduled Old Hall [dates,dates,dates]")]
    [InlineData("status", "cancelled", null, "2026-12-20 scheduled Old Hall [status,status]", "2026-12-20 cancelled Old Hall [status,status,status]")]
    [InlineData("place", null, null, "2026-12-20 scheduled Old Hall [facts.place,place,place]",
        "2026-12-20 scheduled New Hall [facts.place,place,place,place]")]
    public async Task Unmerge_ShouldGiveBackWhatAnUpdateSaid_OnceTheEventHadLostIt(
        string change,
        string? status,
        string? date,
        string without,
        string back)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        var (update, _) = await host.EventAsync("news", Event(Fair, null, date is null ? [] : [Run(date)], role: "update", changes: [change],
            relationStatus: status, venue: change == "place" ? "New Hall" : null));

        var merge = await MergeAwayAsync(host, update);
        (await RunsAsync(host)).Should().Be(without);
        await UnmergeAsync(host, merge);

        (await RunsAsync(host)).Should().Be(back);
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Unmerge_ShouldNotUndoALaterUpdate(bool isWhileAway)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        var (first, _) = await host.EventAsync("first", Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates", "place", "status"],
            relationStatus: "postponed", venue: "New Hall"));
        string later = Event(Fair, null, [Run("2027-01-05")], role: "update", changes: ["dates", "place", "status"], relationStatus: "cancelled",
            venue: "Third Hall");
        if (!isWhileAway)
            await host.EventAsync("later", later);
        var merge = await MergeAwayAsync(host, first);
        if (isWhileAway)
            await host.EventAsync("later", later);
        string runs = await RunsAsync(host);
        runs.Should().StartWith("2027-01-05 cancelled Third Hall [");

        await UnmergeAsync(host, merge);

        (await RunsAsync(host)).Should().Be(runs);
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldGiveARunThatPassedItsAnnouncedDays_WhenTheUpdateThatShortenedItIsTakenBack()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-22", "2026-12-25")], venue: "New Hall"));
        var (news, _) = await host.EventAsync("news", Event(Fair, null, [Run("2026-12-22")], role: "update", changes: ["dates", "status"],
            relationStatus: "postponed"));
        (await ToldAsync(host)).Should().Be("2026-12-22 postponed New Hall");
        host.Clock.Advance(TimeSpan.FromDays(34));

        await CorrectAsync(host, news, "news", Event(Fair, null, [Run("2026-12-21", "2026-12-22")], role: "report", status: "held"));

        (await ToldAsync(host)).Should().Be("2026-12-22/2026-12-25 held New Hall", "the announced days still go on and no update holds the run");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unmerge_ShouldLeaveTheRunsThePostsMade_WhicheverOfTheTwoIsResolvedFirst(bool isSurvivorFirst)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        await host.EventAsync("held", Event(Fair, null, [Run("2026-10-11")], role: "update", changes: ["dates"]));
        var (moved, _) = await host.EventAsync("moved", Event(Fair, null, [Run("2026-12-21")], role: "update", changes: ["status"],
            relationStatus: "postponed"));
        var (fair, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-10-11")], venue: "New Hall"));
        (await RunsAsync(host)).Should().StartWith("2026-12-21 postponed New Hall [").And.NotContain(", ");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var merge = (await host.Posts.MergeAsync(fair, moved)).ValueOrThrow();
        (await host.Subjects().ResolveAsync(fair)).ValueOrThrow();
        await RollAsync(host);
        (await RunsAsync(host)).Should().StartWith("2026-10-11 ");

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await host.Posts.UnmergeAsync(merge.Id)).ValueOrThrow();
        foreach (var post in isSurvivorFirst ? new[] { fair, moved } : [moved, fair])
            (await host.Subjects().ResolveAsync(post)).ValueOrThrow();
        while (await host.Subjects().ProcessDueAsync() > 0) { }

        (await RunsAsync(host)).Should().StartWith("2026-12-21 postponed New Hall [").And.NotContain(", ");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Unmerge_ShouldWithdrawTheRunThatPassed_WhenThePostsToldAgainMakeNoRunOfItsDays()
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (held, _) = await host.EventAsync("held", Event(Fair, null, [Run("2026-10-11")], role: "update", changes: ["dates"]));
        string postponed = Event(Fair, null, [Run("2026-10-11"), Run("2026-11-16", "2026-11-26")], role: "update", changes: ["dates", "status"],
            relationStatus: "postponed", venue: "Old Hall");
        var (moved, _) = await host.EventAsync("moved", postponed);
        (await RunsAsync(host)).Should().Be("2026-11-16/2026-11-26 postponed Old Hall [dates,status,place]");
        var merge = await MergeAwayAsync(host, held);
        await RerunAsync(host, moved, postponed);
        (await RunsAsync(host)).Should().StartWith("2026-10-11 postponed Old Hall [], 2026-11-16/2026-11-26 ", "the postponement alone names both");

        await UnmergeAsync(host, merge);

        (await RunsAsync(host)).Should().StartWith("2026-11-16/2026-11-26 postponed Old Hall [").And.NotContain(", ");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Unmerge_ShouldTellThePostInItsPlace_WhenItIsTheLatestOfTheEvent()
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-19", "2026-12-22")], venue: "New Hall"));
        var (news, _) = await host.EventAsync("news", Event(Fair, null, [Run("2026-12-18")], role: "report", venue: "Old Hall"));
        await CorrectAsync(host, news, "news", Event(Fair, null, [Run("2026-12-18"), Run("2027-01-08")], role: "update",
            changes: ["place", "status"], relationStatus: "postponed", venue: "Old Hall"));
        string runs = await ToldAsync(host);
        runs.Should().Be("2026-12-18 postponed Old Hall, 2027-01-08 postponed Old Hall");

        var merge = await MergeAwayAsync(host, news);
        (await ToldAsync(host)).Should().Be("2026-12-19/2026-12-22 scheduled New Hall");
        await UnmergeAsync(host, merge);

        (await ToldAsync(host)).Should().Be(runs);
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Edit_ShouldAddNoRun_WhenItsAnswerComesAfterALaterPostponement()
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (fair, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-19")], venue: "Old Hall"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.PostAsync("fair", "The fair opens a day later");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.EventAsync("news", Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates", "status"], relationStatus: "postponed",
            venue: "Old Hall"));

        await host.ExtractAsync(fair, "extract-event", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"), "style-fashion/womens-fashion");
        (await host.Subjects().ResolveAsync(fair)).ValueOrThrow();

        (await RunsAsync(host)).Should().StartWith("2026-12-27 postponed Old Hall [").And.NotContain("2026-12-20").And.NotContain("2026-12-19");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Unmerge_ShouldTellTheSurvivorsOwnTextInItsPlace_NotAsNews(bool isAnsweredWhileMerged, bool isEdited)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (fair, _) = await host.EventAsync("fair", Event(Fair, null, [Run(isEdited ? "2026-12-19" : "2026-12-20")], venue: "Old Hall"));
        if (isEdited)
            await CorrectAsync(host, fair, "fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        string postponed = Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates", "status"], relationStatus: "postponed",
            venue: "Old Hall");
        var (news, _) = await host.EventAsync("news", postponed);
        string runs = await RunsAsync(host);
        runs.Should().StartWith("2026-12-27 postponed Old Hall [");

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var merge = (await host.Posts.MergeAsync(fair, news)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        if (isAnsweredWhileMerged)
        {
            await host.ExtractAsync(fair, "extract-event", postponed, "style-fashion/womens-fashion");
            (await host.Subjects().ResolveAsync(fair)).ValueOrThrow();
        }
        while (await host.Subjects().ProcessDueAsync() > 0) { }
        await UnmergeAsync(host, merge.Id);

        (await RunsAsync(host)).Should().StartWith("2026-12-27 postponed Old Hall [").And.NotContain("2026-12-20").And.NotContain("2026-12-19");
        await ReplayAsync(host);
    }

    // Two pages make one post, by one origin or by a merge. One page is corrected; later the other changes its price only.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Capture_ShouldNotTellTheOldTextAsNews_WhenTheOtherPageOfThePostChangesItsPrice(bool isMerged)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        string? origin = isMerged ? null : "fair-1";
        string corrected = Event(Fair, null, [Run("2026-12-21")], venue: "Old Hall");
        var post = await CaptureAsync(host, "a", "Day twenty", 50_000, origin);
        await AnswerAsync(host, post, Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        var other = await CaptureAsync(host, "b", isMerged ? "Day twenty-one" : "Day twenty", 50_000, origin);
        if (isMerged)
        {
            await host.ExtractAsync(other, "extract-event", corrected, "style-fashion/womens-fashion");
            (await host.Posts.MergeAsync(post, other)).ValueOrThrow();
        }
        else
        {
            other.Should().Be(post, "the pages name one origin");
            await CaptureAsync(host, "b", "Day twenty-one", 50_000, origin);
        }

        await AnswerAsync(host, post, corrected);
        await host.EventAsync("moved", Postponed("2026-12-27"));
        host.Clock.Advance(TimeSpan.FromHours(6));
        await CaptureAsync(host, "a", "Day twenty", 60_000, origin);
        while (await host.Subjects().ProcessDueAsync() > 0) { }

        (await RunsAsync(host)).Should().StartWith("2026-12-27 postponed Old Hall [");
        await ReplayAsync(host);
    }

    // The merge drops the survivor's own text, its venue with it; the dates a later post told stay.
    [Theory]
    [InlineData("announcement")]
    [InlineData("update")]
    public async Task Merge_ShouldNotTellTheMergedPostsOldTextAsNews(string survivorRole)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (survivor, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        if (survivorRole == "update")
            (survivor, _) = await host.EventAsync("place", Event(Fair, null, role: "update", changes: ["place"], venue: "New Hall"));
        var (moved, _) = await host.EventAsync("moved", Postponed("2026-12-27"));
        await host.EventAsync("moved-again", Postponed("2026-12-30"));

        host.Clock.Advance(TimeSpan.FromHours(1));
        (await host.Posts.MergeAsync(survivor, moved)).ValueOrThrow();
        await AnswerAsync(host, survivor, Postponed("2026-12-27"));
        while (await host.Subjects().ProcessDueAsync() > 0) { }

        (await RunsAsync(host)).Should().StartWith("2026-12-30 postponed ");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Merge_ShouldKeepTheRun_WhenTheMergedUpdateIsTheNewest(bool isIntoAnnouncement)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (fair, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        await host.EventAsync("repeat", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        var (moved, _) = await host.EventAsync("moved", Postponed("2026-12-27"));
        string runs = await RunsAsync(host);

        host.Clock.Advance(TimeSpan.FromHours(1));
        (await host.Posts.MergeAsync(isIntoAnnouncement ? fair : moved, isIntoAnnouncement ? moved : fair)).ValueOrThrow();
        if (isIntoAnnouncement)
            await AnswerAsync(host, fair, Postponed("2026-12-27"));
        else
            (await host.Subjects().ResolveAsync(moved)).ValueOrThrow();
        while (await host.Subjects().ProcessDueAsync() > 0) { }

        (await RunsAsync(host)).Should().Be(runs);
        await ReplayAsync(host);
    }

    // The older post is merged into the newer one; later the older page's text is the post's again.
    [Theory]
    [InlineData("price")]
    [InlineData("gone")]
    public async Task Merge_ShouldNotTellTheMergedPostsTextAsNews_WhenItSurfacesLater(string how)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        string first = Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall");
        var older = await CaptureAsync(host, "older", "Day twenty", 50_000, null);
        await AnswerAsync(host, older, first);
        var newer = await CaptureAsync(host, "newer", "Day twenty-one", 50_000, null);
        await AnswerAsync(host, newer, Event(Fair, null, [Run("2026-12-21")], venue: "Old Hall"));
        (await host.Posts.MergeAsync(newer, older)).ValueOrThrow();
        (await host.Subjects().ResolveAsync(newer)).ValueOrThrow();
        await host.EventAsync("moved", Postponed("2026-12-27"));
        host.Clock.Advance(TimeSpan.FromHours(6));

        if (how == "price")
            await CaptureAsync(host, "older", "Day twenty", 60_000, null);
        else
            await GoneAsync(host, "newer");
        await AnswerAsync(host, newer, first);
        while (await host.Subjects().ProcessDueAsync() > 0) { }

        (await RunsAsync(host)).Should().StartWith("2026-12-27 postponed Old Hall [");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Check_ShouldNotTellTheOlderTextAsNews_WhenThePageOfTheNewerTextIsGone()
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (fair, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], venue: "Old Hall"));
        // A second page of the same announcement, joined by an operator, that states the corrected day.
        string corrected = Event(Fair, null, [Run("2026-12-21")], venue: "Old Hall");
        var (copy, _) = await host.EventAsync("copy", corrected);
        (await host.Posts.MergeAsync(fair, copy)).ValueOrThrow();
        await AnswerAsync(host, fair, corrected);
        await host.EventAsync("moved", Postponed("2026-12-27"));

        host.Clock.Advance(TimeSpan.FromHours(1));
        await GoneAsync(host, "copy");
        while (await host.Subjects().ProcessDueAsync() > 0) { }

        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_links WHERE external_key='copy'")).Should().Be("gone");
        (await RunsAsync(host)).Should().StartWith("2026-12-27 postponed Old Hall [");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Unmerge_ShouldQueueBothPostsAgain_WhenAWorkerHoldsTheirRow()
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        var (other, _) = await host.EventAsync("copy", Event(Fair, null, [Run("2027-01-10")]));
        var merge = (await host.Posts.MergeAsync(other, post)).ValueOrThrow();
        await host.ExecuteAsync("""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,lease_owner,lease_until,attempts)
            SELECT r.post_id,'subject-resolve',r.content_hash,@now,@now,'worker',@now + interval '2 minutes',1 FROM scfd.subject_relations r WHERE r.post_id=@post
            """, ("now", host.Clock.GetUtcNow()), ("post", post));

        (await host.Posts.UnmergeAsync(merge.Id)).ValueOrThrow();

        (await host.ScalarAsync<string>("SELECT string_agg(attempts || ':' || COALESCE(lease_owner,'free') || ':' || (queued_at>@now),',' ORDER BY lease_owner) FROM scfd.post_work",
            ("now", host.Clock.GetUtcNow()))).Should().Be("0:worker:true,0:free:false", "the worker may have read the post while it was merged");
    }

    [Theory]
    [InlineData(PostTagsConstants.WorkKind)]
    [InlineData(PostExtractionConstants.EventUseCase)]
    public async Task Unmerge_ShouldLeaveTheWorkQueued_WhenAWorkerSettlesTheRowItReadAsMerged(string kind)
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer());
        var keep = (await host.SaveAsync("keep", "Fair", "The first notice of the fair, long enough to be a post of its own.")).Post.Id;
        var away = (await host.SaveAsync("away", "Fair", "Another notice of the fair, long enough to be a post of its own.")).Post.Id;
        if (kind != PostTagsConstants.WorkKind)
            await host.Tags.ProcessDueAsync();
        var merge = (await host.Posts.MergeAsync(keep, away)).ValueOrThrow();
        var store = host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var claim = (await PostgresPostWorkRepository.ClaimAsync(store, [kind], "worker", host.Clock.GetUtcNow(), TimeSpan.FromMinutes(5), 10,
            CancellationToken.None)).Single(row => row.PostId == away);

        // The worker has read the post as merged away and drops its row; the unmerge commits in between.
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        (await host.Posts.UnmergeAsync(merge.Id)).ValueOrThrow();
        await PostgresPostWorkRepository.SettleAsync(store, claim, null, null, CancellationToken.None);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE post_id=@post AND kind=@kind", ("post", away), ("kind", kind)))
            .Should().Be(1, "the post is live again and still waits for this work");
    }

    [Fact]
    public async Task Cancellation_ShouldReachOnlyTheRunItNames_AndLeaveItWhenCorrected()
    {
        await using var host = await StartAsync();
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20"), Run("2027-01-10")]));
        var (canceller, _) = await host.EventAsync("off", Cancelled([Run("2027-01-10")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [], 2027-01-10 cancelled - [status]");
        await ReplayAsync(host);

        await CorrectAsync(host, canceller, "off", Cancelled([Run("2026-12-20")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 cancelled - [status], 2027-01-10 scheduled - [status,status]");

        await CorrectAsync(host, canceller, "off", Event(Fair, null, role: "mention"));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [status,status], 2027-01-10 scheduled - [status,status]");

        await host.EventAsync("spring", Cancelled([Run("2027-03-05")]));

        (await RunsAsync(host)).Should().EndWith(", 2027-03-05 cancelled - []", "a stated date no run has is a run of its own");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Cancellation_ShouldReachARun_WhenItComesToTheCancelledDateLater()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        await host.EventAsync("off", Event(Fair, null, [Run("2026-12-06"), Run("2026-12-27")], role: "update", changes: ["status"],
            relationStatus: "cancelled", status: "cancelled", venue: "Old Hall"));

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-27")], role: "update", changes: ["dates"]));

        (await RunsAsync(host)).Should().Be("2026-12-06 cancelled Old Hall [], 2026-12-27 cancelled Old Hall [dates,status,place]");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Cancellation_ShouldReachEveryRunItNames_WhenThePostAnnouncedOtherDates()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20"), Run("2027-01-10")]));

        await CorrectAsync(host, post, "fair", Cancelled([Run("2026-12-27"), Run("2027-01-10")]));

        (await RunsAsync(host)).Should().Be("2026-12-27 cancelled - [dates,status], 2027-01-10 cancelled - [status]");
        await ReplayAsync(host);
    }

    [Theory]
    [InlineData(null, "2027")]
    [InlineData(null, "2026")]
    [InlineData("2027", "2027")]
    public async Task Cancellation_ShouldReachARunOverNewYear_WhenItNamesAYearTheRunTouches(string? label, string cancelledLabel)
    {
        await using var host = await StartAsync();
        await host.EventAsync("last", Event(Fair, null, [Run("2025-12-25", "2026-01-05")]));
        await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-25", "2027-01-05")], editionLabel: label));

        await host.EventAsync("off", Event(Fair, null, role: "update", changes: ["status"], relationStatus: "cancelled", editionLabel: cancelledLabel));

        (await RunsAsync(host)).Should().Be("2025-12-25/2026-01-05 scheduled - [], 2026-12-25/2027-01-05 cancelled - [status]");
    }

    [Fact]
    public async Task Correction_ShouldKeepARunAnotherPostCancelled_AndAddTheNewDate()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        await host.EventAsync("off", Event(Fair, null, role: "update", changes: ["status"], relationStatus: "cancelled"));

        await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-27")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 cancelled - [status], 2026-12-27 scheduled - []");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldWork_AfterItsEventWasMergedOrKeptApart()
    {
        await using var host = await StartAsync(options => options.CandidateFloor = 0.6);
        var (_, tashkent) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")]));
        var (other, twin) = await host.EventAsync("festival", Event("Alisher Reading Days", null, [Run("2026-12-20")]));
        var (_, samarkand) = await host.EventAsync("samarkand", Event(Fair, null, [Run("2027-02-10")], city: "Samarkand"));
        (await host.Subjects().MergeAsync(twin.SubjectId!.Value, tashkent.SubjectId!.Value)).ValueOrThrow();
        (await host.Subjects().SplitAsync(samarkand.SubjectId!.Value, tashkent.SubjectId.Value)).ValueOrThrow();

        await CorrectAsync(host, other, "festival", Event("Alisher Reading Days", null, [Run("2026-12-27")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [merged], 2026-12-27 scheduled - [], 2027-02-10 scheduled - []");

        await CorrectAsync(host, other, "festival", Event("Alisher Reading Days", null, [Run("2026-12-20")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [merged], 2027-02-10 scheduled - []");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task PostThatLeavesItsEvent_ShouldTakeTheRunsOnlyItStatedAlong()
    {
        await using var host = await StartAsync();
        var (renamed, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20"), Run("2027-01-10")]));
        await host.EventAsync("copy", Event(Fair, null, [Run("2027-01-10")]));

        await CorrectAsync(host, renamed, "fair", Event("Samarkand Silk Expo", null, [Run("2026-12-20")]));

        (await RunsAsync(host)).Should().Be("2026-12-20 scheduled - [], 2027-01-10 scheduled - []");
        (await host.ScalarAsync<string>("""
            SELECT string_agg(e.name || ' ' || o.starts, ', ' ORDER BY o.starts) FROM scfd.subject_occurrences o JOIN scfd.subjects e ON e.id=o.subject_id
            """)).Should().Be("Samarkand Silk Expo 2026-12-20, Navoi Book Fair 2027-01-10");

        await host.PostAsync("fair", "Now a flat for rent.");
        await host.ExtractAsync(renamed, "extract-listing", Listing(500m), "real-estate/apartments");
        (await host.Subjects().ResolveAsync(renamed)).ValueOrThrow();

        (await RunsAsync(host)).Should().Be("2027-01-10 scheduled - []", "a post that became a listing states no run");
        await ReplayAsync(host);
    }

    [Fact]
    public async Task Correction_ShouldKeepItsEvent_WhenOnlyThisPostNamedTheWrongCity()
    {
        await using var host = await StartAsync();
        var (post, created) = await host.EventAsync("fair", Event(Fair, null, [Run("2026-12-20")], city: "Tashkent"));

        var corrected = await CorrectAsync(host, post, "fair", Event(Fair, null, [Run("2026-12-20")], city: "Samarkand"));

        corrected.SubjectId.Should().Be(created.SubjectId!.Value);
        (await host.ScalarAsync<string>("""
            SELECT (e.facts->'place'->>'city') || ' ' || (o.place->>'city') FROM scfd.subject_occurrences o JOIN scfd.subjects e ON e.id=o.subject_id
            """)).Should().Be("Samarkand Samarkand");
        (await FeedAsync(host)).Should().Be("created, added 2026-12-20, updated 2026-12-20 place");
    }

    [Fact]
    public async Task DailyPass_ShouldWithdrawTheRunOfAPurgedPost()
    {
        await using var host = await StartAsync();
        var (purged, _) = await host.EventAsync("fair", Event(Fair, null, [Run("2025-12-20"), Run("2026-12-20"), Run("2027-01-10")]));
        await host.EventAsync("copy", Event(Fair, null, [Run("2027-01-10")]));

        (await RollAsync(host)).Should().Be(0);

        await host.ExecuteAsync("UPDATE scfd.posts SET purged_at=now() WHERE id=@post", ("post", purged));

        (await RollAsync(host)).Should().Be(1);
        (await RunsAsync(host)).Should().Be("2025-12-20 scheduled - [], 2027-01-10 scheduled - []");
        (await RollAsync(host)).Should().Be(0);
    }

    /// <summary>Announces two runs a month apart, so the event predicts one on 20 February.</summary>
    private static async Task MonthlyAsync(TagsHost host)
    {
        await host.EventAsync("december", Event(Fair, null, [Run("2026-12-20")]));
        await host.EventAsync("january", Event(Fair, null, [Run("2027-01-20")]));
        (await host.ScalarAsync<string>("SELECT starts::text FROM scfd.subject_occurrences WHERE is_predicted")).Should().Be("2027-02-20");
    }

    /// <summary>Saves a post a minute after the last one, with the date its source gives it, if any.</summary>
    private static async Task<Guid> SavePostAsync(
        TagsHost host,
        string key,
        string? postedAt)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var post = await host.PostAsync(key, $"{key} {Guid.NewGuid():N}");
        if (postedAt is not null)
            await host.ExecuteAsync("UPDATE scfd.posts SET base=jsonb_set(base,'{postedAt}',jsonb_build_object('value',@date)) WHERE id=@post",
                ("date", postedAt), ("post", post));

        return post;
    }

    /// <summary>Captures a page about the fair a minute later; pages that name one origin make one post.</summary>
    private static async Task<Guid> CaptureAsync(
        TagsHost host,
        string key,
        string day,
        decimal price,
        string? origin)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        string text = $"{day} of a long enough text about the book fair in the city, with its halls and hours.";
        string page = $"https://mstar.uz/{key}", body = $"{text} {price}";
        var capture = new Capture
        {
            ExternalKey = key, OriginKey = origin, Url = page, RequestUrl = page, FinalUrl = page, CapturedAtUtc = host.Clock.GetUtcNow(),
            Body = Encoding.UTF8.GetBytes(body), ContentProjection = body, HttpStatus = 200, ContentType = "text/html",
        };
        var envelope = PostStoreTests.Envelope("Fair", text) with { Prices = [new() { Amount = price, Currency = "UZS" }] };

        return (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow().Post.Id;
    }

    /// <summary>Finds the page of <paramref name="key"/> gone, as a link check the source declares does.</summary>
    private static async Task GoneAsync(TagsHost host, string key)
    {
        await host.ExecuteAsync("UPDATE scfd.post_links SET check_capability='full'");
        (await host.Posts.ObserveLinkAsync(host.ContentSourceId,
            new() { ExternalKey = key, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow();
    }

    /// <summary>Gives a saved post its answer a quarter of an hour later, as after a failed one, and resolves it.</summary>
    private static async Task AnswerAsync(
        TagsHost host,
        Guid post,
        string answer)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(15));
        await host.ExtractAsync(post, "extract-event", answer, "style-fashion/womens-fashion");
        (await host.Subjects().ResolveAsync(post)).ValueOrThrow();
    }

    private static Task<List<Guid>> StaleAsync(TagsHost host)
    {
        return PostgresSubjectRepository.ReadStaleEventsAsync(
            host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime),
            CancellationToken.None);
    }

    /// <summary>Merges a post into one about nothing and runs the daily pass, a minute later each.</summary>
    private static async Task<Guid> MergeAwayAsync(TagsHost host, Guid post)
    {
        var survivor = await host.PostAsync($"survivor-{post:N}", $"About nothing {post:N}");
        var merge = (await host.Posts.MergeAsync(survivor, post)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await RollAsync(host);

        return merge.Id;
    }

    /// <summary>Undoes a merge and lets the worker drain what that queued.</summary>
    private static async Task UnmergeAsync(TagsHost host, Guid merge)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await host.Posts.UnmergeAsync(merge)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        while (await host.Subjects().ProcessDueAsync() > 0) { }
    }

    private static string Cancelled(object[] runs)
    {
        return Event(
            Fair,
            null,
            runs,
            role: "update",
            changes: ["status"],
            relationStatus: "cancelled",
            status: "cancelled");
    }

    private static string Postponed(string day)
    {
        return Event(Fair, null, [Run(day)], role: "update", changes: ["dates", "status"], relationStatus: "postponed", venue: "Old Hall");
    }

    private static Task<SubjectResolveOutcome> CorrectAsync(
        TagsHost host,
        Guid post,
        string key,
        string answer)
    {
        return host.ReviseAsync(post, key, "extract-event", answer);
    }

    /// <summary>Replaces the answer of a post's unchanged text, as a re-run does, and resolves the post.</summary>
    private static async Task RerunAsync(
        TagsHost host,
        Guid post,
        string answer)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.ExecuteAsync("UPDATE scfd.post_extractions SET answer=CAST(@answer AS jsonb),updated_at=@now WHERE post_id=@post",
            ("answer", answer), ("now", host.Clock.GetUtcNow()), ("post", post));
        (await host.Subjects().ResolveAsync(post)).ValueOrThrow();
    }

    /// <summary>Resolves every live bound post again, and expects the same runs and no new change in the feed.</summary>
    private static async Task ReplayAsync(TagsHost host)
    {
        string runs = await RunsAsync(host);
        long feed = await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_events");
        foreach (var post in await host.ScalarAsync<Guid[]>("""
                     SELECT array_agg(r.post_id ORDER BY r.created_at) FROM scfd.subject_relations r JOIN scfd.posts p ON p.id=r.post_id WHERE p.merged_into IS NULL
                     """))
            (await host.Subjects().ResolveAsync(post)).ValueOrThrow();

        (await RunsAsync(host)).Should().Be(runs, "a replay states nothing new");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_events")).Should().Be(feed);
    }

    /// <summary>Reads every real run as its dates, status, venue and the fields of its history.</summary>
    private static Task<string> RunsAsync(TagsHost host)
    {
        return host.ScalarAsync<string>("""
            SELECT COALESCE(string_agg(concat(o.starts,'/' || o.ends,' ',o.status,' ',COALESCE(o.place->>'venue','-'),' [',
                (SELECT string_agg(h->>'field',',' ORDER BY n) FROM jsonb_array_elements(o.history) WITH ORDINALITY AS t(h,n)),']'),', ' ORDER BY o.starts,o.ends NULLS FIRST),'')
            FROM scfd.subject_occurrences o WHERE NOT o.is_predicted
            """);
    }

    /// <summary>Reads every real run as its dates, status and venue.</summary>
    private static Task<string> ToldAsync(TagsHost host)
    {
        return host.ScalarAsync<string>("""
            SELECT COALESCE(string_agg(concat(o.starts,'/' || o.ends,' ',o.status,' ',COALESCE(o.place->>'venue','-')),', ' ORDER BY o.starts,o.ends NULLS FIRST),'')
            FROM scfd.subject_occurrences o WHERE NOT o.is_predicted
            """);
    }

    /// <summary>Reads the change feed's events about real runs, after the one that created the event.</summary>
    private static Task<string> FeedAsync(TagsHost host)
    {
        return host.ScalarAsync<string>("""
            SELECT string_agg(concat_ws(' ',split_part(type,'.',2),payload->'occurrence'->>'starts',
                (SELECT string_agg(u,'+' ORDER BY n) FROM jsonb_array_elements_text(payload->'updates') WITH ORDINALITY AS t(u,n))),', ' ORDER BY id)
            FROM scfd.subject_events WHERE type NOT IN ('subject.updated','occurrence.predicted') AND NOT COALESCE(CAST(payload->'occurrence'->>'isPredicted' AS boolean),false)
            """);
    }

    private static Task<int> RollAsync(TagsHost host)
    {
        return SubjectBroker.RollPredictionsAsync(
            host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey),
            host.Scoped.GetRequiredService<IOptionsMonitor<SubjectOptions>>().CurrentValue, host.Clock.GetUtcNow(), CancellationToken.None);
    }
}
