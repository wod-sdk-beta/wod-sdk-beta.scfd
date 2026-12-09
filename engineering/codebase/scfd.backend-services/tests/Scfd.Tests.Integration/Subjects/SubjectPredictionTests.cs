using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Integration.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;
using static Scfd.Tests.Integration.Subjects.SubjectsHost;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>The predicted next run follows the clock: a passed next start moves one period on, an event two runs overdue
/// predicts nothing, and the worker's daily pass applies both to stored events with their change-feed rows.</summary>
public sealed class SubjectPredictionTests
{
    private const string Tfw = "Tashkent Fashion Week";

    [Fact]
    public async Task Resolve_ShouldPredictOnOrAfterToday_AndNothingForAnEventTwoRunsOverdue()
    {
        await using var host = await StartAsync();

        var (_, late) = await host.EventAsync("late-2024", Event(Tfw, null, [Run("2024-10-21", "2024-10-26")]));
        var lateId = late.SubjectId!.Value;
        var (_, lateAgain) = await host.EventAsync("late-2025", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")]));
        lateAgain.SubjectId.Should().Be(lateId);

        (await PredictedAsync(host, lateId)).Should().Be("2027-10-20", "the 2026 run passed unreported, so the prediction moves one year on");

        var (_, dormant) = await host.EventAsync("dormant-2023", Event("Samarkand Craft Days", null, [Run("2023-05-10")], city: "Samarkand"));
        var dormantId = dormant.SubjectId!.Value;
        var (_, dormantAgain) = await host.EventAsync("dormant-2024",
            Event("Samarkand Craft Days", null, [Run("2024-05-08")], city: "Samarkand"));
        dormantAgain.SubjectId.Should().Be(dormantId);

        (await PredictedAsync(host, dormantId)).Should().BeEmpty("an event two runs overdue predicts nothing");
    }

    [Fact]
    public async Task DailyPass_ShouldRollAPassedPredictionOn_ThenWithdrawIt_WithFeedRows()
    {
        await using var host = await StartAsync();
        var (_, created) = await host.EventAsync("tfw-2025", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")]));
        var subjectId = created.SubjectId!.Value;
        var (_, bound) = await host.EventAsync("tfw-2026", Event(Tfw, null, [Run("2026-10-19", "2026-10-24")]));
        bound.SubjectId.Should().Be(subjectId);

        (await PredictedAsync(host, subjectId)).Should().Be("2027-10-19");
        (await RollAsync(host)).Should().Be(0, "no stored prediction lies before today");

        host.Clock.SetUtcNow(new DateTimeOffset(2027, 10, 25, 9, 0, 0, TimeSpan.Zero));

        (await RollAsync(host)).Should().Be(1);
        (await PredictedAsync(host, subjectId)).Should().Be("2028-10-19", "the passed run moves one period on");
        (await RollAsync(host)).Should().Be(0, "the moved prediction lies after today");

        host.Clock.SetUtcNow(new DateTimeOffset(2028, 11, 1, 9, 0, 0, TimeSpan.Zero));

        (await RollAsync(host)).Should().Be(1);
        (await PredictedAsync(host, subjectId)).Should().BeEmpty("the event is two runs overdue");
        (await host.ScalarAsync<string>("SELECT string_agg(type, ',' ORDER BY id) FROM scfd.subject_events WHERE subject_id=@subject AND post_id IS NULL",
            ("subject", subjectId))).Should().Be("occurrence.predicted,occurrence.removed");
        (await host.ScalarAsync<string>("SELECT cadence_type FROM scfd.subjects WHERE id=@subject", ("subject", subjectId))).Should().Be("annual");
    }

    private static Task<string> PredictedAsync(TagsHost host, Guid subjectId) => host.ScalarAsync<string>("""
        SELECT COALESCE(string_agg(starts::text, ',' ORDER BY starts), '') FROM scfd.subject_occurrences WHERE subject_id=@subject AND is_predicted
        """, ("subject", subjectId));

    private static Task<int> RollAsync(TagsHost host) => SubjectBroker.RollPredictionsAsync(
        host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey),
        host.Scoped.GetRequiredService<IOptionsMonitor<SubjectOptions>>().CurrentValue, host.Clock.GetUtcNow(), CancellationToken.None);
}
