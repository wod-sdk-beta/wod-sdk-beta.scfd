using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.Subjects;

/// <summary>The change feed's before/after comparison of a subject: the events it appends and their payloads.</summary>
public sealed class SubjectEventLogTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Post = Guid.NewGuid();

    [Fact]
    public void Diff_ShouldCreateTheSubjectThenAddItsRunsEarliestFirst_WhenTheSubjectIsNew()
    {
        var subject = Subject();
        var later = Row(subject, new DateOnly(2026, 10, 19));
        var earlier = Row(subject, new DateOnly(2025, 10, 20));
        var predicted = Row(subject, new DateOnly(2027, 10, 18), predicted: true);

        var events = SubjectEventLog.Diff(null, subject, [later, predicted, earlier], Post, At, new());

        events.Select(row => (row.Type, row.OccurrenceId)).Should().Equal((SubjectEventType.SubjectCreated, (Guid?)null),
            (SubjectEventType.OccurrenceAdded, earlier.Id), (SubjectEventType.OccurrenceAdded, later.Id), (SubjectEventType.OccurrencePredicted, predicted.Id));
        events.Should().OnlyContain(row => row.SubjectId == subject.Id && row.PostId == Post && row.At == At
            && row.Domain == "style-fashion" && row.SubjectType == "event");
        events.Select(row => row.Id).Should().OnlyHaveUniqueItems();
        events[0].Payload["name"]!.GetValue<string>().Should().Be("Tashkent Fashion Week");
        events[1].Payload["occurrence"]!["starts"]!.GetValue<string>().Should().Be("2025-10-20");
        events[1].Payload["occurrence"]!["place"]!["city"]!.GetValue<string>().Should().Be("Tashkent");
        events[3].Payload["replacesOccurrenceId"].Should().BeNull("nothing was predicted before");
    }

    [Fact]
    public void Diff_ShouldConfirmThePredictedRun_AndPredictTheNextOne()
    {
        var subject = Subject();
        var held = Row(subject, new DateOnly(2025, 10, 20));
        var predicted = Row(subject, new DateOnly(2026, 10, 19), predicted: true);
        var before = SubjectEventLog.Take(subject, [held, predicted]);
        predicted.IsPredicted = false;
        predicted.Certainty = "stated";
        predicted.Starts = new DateOnly(2026, 10, 18);
        var next = Row(subject, new DateOnly(2027, 10, 18), predicted: true);

        var events = SubjectEventLog.Diff(before, subject, [held, predicted, next], Post, At, new());

        events.Select(row => (row.Type, row.OccurrenceId)).Should().Equal((SubjectEventType.OccurrenceConfirmed, predicted.Id),
            (SubjectEventType.OccurrencePredicted, next.Id));
        events[0].Payload["previous"]!["isPredicted"]!.GetValue<bool>().Should().BeTrue();
        events[0].Payload["occurrence"]!["isPredicted"]!.GetValue<bool>().Should().BeFalse();
        events[0].Payload["updates"]!.AsArray().Select(change => change!.GetValue<string>()).Should().Equal("dates");
        events[1].Payload["replacesOccurrenceId"].Should().BeNull("the earlier prediction turned real");
    }

    [Fact]
    public void Diff_ShouldReplaceAPrediction_AndRemoveOneWithNoReplacement()
    {
        var subject = Subject();
        var old = Row(subject, new DateOnly(2026, 10, 19), predicted: true);
        var before = SubjectEventLog.Take(subject, [old]);
        var changes = new OccurrenceChanges();
        changes.Remove(old);
        var moved = Row(subject, new DateOnly(2026, 11, 2), predicted: true);

        var replaced = SubjectEventLog.Diff(before, subject, [old, moved], Post, At, changes);
        var removed = SubjectEventLog.Diff(before, subject, [old], Post, At, changes);

        replaced.Should().ContainSingle().Which.Type.Should().Be(SubjectEventType.OccurrencePredicted);
        replaced[0].Payload["replacesOccurrenceId"]!.GetValue<string>().Should().Be(old.Id.ToString("D"));
        removed.Should().ContainSingle().Which.Type.Should().Be(SubjectEventType.OccurrenceRemoved);
        removed[0].OccurrenceId.Should().Be(old.Id);
        removed[0].Payload["occurrence"]!["isPredicted"]!.GetValue<bool>().Should().BeTrue("the removed run's last state");
    }

    [Fact]
    public void Diff_ShouldNameWhatMoved_WhenARealRunIsPostponedAndMoved()
    {
        var subject = Subject();
        var run = Row(subject, new DateOnly(2026, 10, 19));
        var before = SubjectEventLog.Take(subject, [run]);
        run.Starts = new DateOnly(2026, 11, 16);
        run.Ends = new DateOnly(2026, 11, 20);
        run.Status = OccurrenceStatus.Postponed;
        run.Place = new JsonObject { ["venue"] = "Humo Arena", ["city"] = "Tashkent", ["country"] = "Uzbekistan" };

        var events = SubjectEventLog.Diff(before, subject, [run], Post, At, new());

        var changed = events.Should().ContainSingle().Which;
        changed.Type.Should().Be(SubjectEventType.OccurrenceUpdated);
        changed.Payload["updates"]!.AsArray().Select(change => change!.GetValue<string>()).Should().Equal("dates", "status", "place");
        changed.Payload["previous"]!["status"]!.GetValue<string>().Should().Be("scheduled");
        changed.Payload["occurrence"]!["status"]!.GetValue<string>().Should().Be("postponed");
        changed.Payload["occurrence"]!["place"]!["venue"]!.GetValue<string>().Should().Be("Humo Arena");
    }

    [Fact]
    public void Diff_ShouldChangeTheSubject_WhenItsStatusCadenceOrPriceMoves_AndAppendNothingOtherwise()
    {
        var listing = Subject("listing");
        listing.Facts["priceSpread"] = new JsonArray(new JsonObject { ["currency"] = "USD", ["min"] = 500, ["max"] = 500 });
        var before = SubjectEventLog.Take(listing, []);

        SubjectEventLog.Diff(before, listing, [], Post, At, new()).Should().BeEmpty();

        listing.Status = SubjectStatus.Sold;
        listing.Facts["priceSpread"] = new JsonArray(new JsonObject { ["currency"] = "USD", ["min"] = 450, ["max"] = 500 });
        var changed = SubjectEventLog.Diff(before, listing, [], Post, At, new()).Should().ContainSingle().Which;
        changed.Type.Should().Be(SubjectEventType.SubjectUpdated);
        changed.Payload["updates"]!.AsArray().Select(change => change!.GetValue<string>()).Should().Equal("status", "price");
        changed.Payload["status"]!.GetValue<string>().Should().Be("sold");

        var annual = Subject();
        var cadence = SubjectEventLog.Take(annual, []);
        annual.Cadence = "annual";
        SubjectEventLog.Diff(cadence, annual, [], Post, At, new()).Single().Payload["updates"]!.AsArray().Single()!.GetValue<string>().Should().Be("cadence");
    }

    [Fact]
    public void MergedAndSplit_ShouldNameTheOtherSubject_AndNoPost()
    {
        var from = Subject();
        var into = Guid.NewGuid();

        var merged = SubjectEventLog.Merged(from, into, At);
        var split = SubjectEventLog.Split(from, into, At);

        (merged.Type, merged.PostId, merged.Payload["relatedSubjectId"]!.GetValue<string>()).Should().Be((SubjectEventType.SubjectMerged, (Guid?)null, into.ToString("D")));
        (split.Type, split.Payload["relatedSubjectId"]!.GetValue<string>()).Should().Be((SubjectEventType.SubjectSplit, into.ToString("D")));
    }

    [Fact]
    public void Model_ShouldLeaveAnEmptyPlaceOut()
    {
        var subject = Subject();
        var row = Row(subject, new DateOnly(2026, 1, 1));
        row.Place = new JsonObject { ["venue"] = null, ["city"] = " ", ["country"] = null };

        SubjectEventLog.Model(row).Place.Should().BeNull();
    }

    private static SubjectEntity Subject(string type = "event")
    {
        return new()
        {
            Id = Guid.NewGuid(), SubjectType = type, Name = "Tashkent Fashion Week", NameKey = "fashion tashkent week",
            PrimaryDomain = "style-fashion", FirstSeenAt = At, LastSeenAt = At,
        };
    }

    private static OccurrenceEntity Row(
        SubjectEntity subject,
        DateOnly starts,
        bool predicted = false)
    {
        return new()
        {
            Id = Guid.NewGuid(), SubjectId = subject.Id, Label = starts.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), Starts = starts,
            Ends = starts.AddDays(5), Precision = "day", Certainty = predicted ? "estimated" : "stated", IsPredicted = predicted, Status = OccurrenceStatus.Scheduled,
            Place = new JsonObject { ["venue"] = "Uzexpocentre", ["city"] = "Tashkent", ["country"] = "Uzbekistan" },
        };
    }
}
