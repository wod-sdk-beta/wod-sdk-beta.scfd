using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using WoD.Sdk.Beta.Be.Ai.Budgets;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Prices;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace Ai.Tests.Unit.Budgets;

/// <summary>The spend guard's reading service over a fake inference log: window, reuse and an unreadable log.</summary>
public sealed class ProcessingBudgetTests
{
    private const string Section = "Ai:Budget";

    private static readonly DateTimeOffset Start = new(2026, 11, 19, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Read_ShouldSumEveryUseCase_FromTheWindowStartToOneSecondPastNow()
    {
        var log = new FakeLog(
            Totals("extract-listing", "anthropic", "claude-sonnet-5-5", attempts: 2, cost: 3_000_000),
            Totals("post-tags", "anthropic", "claude-haiku-5-5", attempts: 40, cost: 1_500_000));
        using var host = Build(log, options => options.LimitUsd = 10m);

        var reading = await host.Budget.ReadAsync();

        reading.Status.Should().Be(BudgetStatus.Open);
        reading.SpentMicroUsd.Should().Be(4_500_000);
        reading.ReadAtUtc.Should().Be(Start);
        reading.Rows.Select(row => (row.UseCase, row.Model, row.Attempts, row.CostMicroUsd)).Should().Equal(
            ("extract-listing", "anthropic/claude-sonnet-5-5", 2L, 3_000_000L), ("post-tags", "anthropic/claude-haiku-5-5", 40L, 1_500_000L));
        var query = log.Queries.Should().ContainSingle().Subject;
        query.FromUtc.Should().Be(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
        query.ToUtc.Should().Be(Start.AddSeconds(1));
        query.Scopes.Should().BeNullOrEmpty("every data scope counts");
    }

    [Fact]
    public async Task Read_ShouldCountTheCallsOfModelsWithNoPrice_AndWarnOncePerModel()
    {
        var log = new FakeLog(
            Totals("post-tags", "anthropic", "claude-haiku-5-5", attempts: 40, cost: 1_500_000),
            Totals("post-tags", "anthropic", "claude-sonnet-5-5", attempts: 2, cost: 0),
            Totals("extract-listing", "anthropic", "claude-sonnet-5-5", attempts: 3, cost: 0));
        // Sonnet's price starts tomorrow, so no price is in effect for it yet.
        var prices = new FakePrices(Price("claude-haiku-5-5", Start.AddMonths(-1)), Price("claude-sonnet-5-5", Start.AddDays(1)));
        var warnings = new Warnings();
        using var host = Build(log, options => options.LimitUsd = 10m, prices: prices, warnings: warnings);

        (await host.Budget.ReadAsync()).UnpricedCalls.Should().Be(5);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await host.Budget.ReadAsync()).UnpricedCalls.Should().Be(5);

        log.Queries.Should().HaveCount(2);
        warnings.Messages.Should().ContainSingle().Which.Should().Contain("anthropic/claude-sonnet-5-5 has no price");
    }

    [Fact]
    public async Task Read_ShouldKeepTheCallsMadeBeforeAModelsFirstPrice_UntilTheWindowEnds()
    {
        var log = new FakeLog(
            Totals("post-tags", "anthropic", "claude-haiku-5-5", attempts: 40, cost: 1_500_000),
            Totals("post-tags", "anthropic", "claude-sonnet-5-5", attempts: 9, cost: 20_000));
        // Sonnet was priced an hour ago and repriced since; the log holds five calls it made before the first price.
        var priced = Start.AddHours(-1);
        log.TotalsUntil[priced] =
        [
            Totals("post-tags", "anthropic", "claude-haiku-5-5", attempts: 30, cost: 1_000_000),
            Totals("post-tags", "anthropic", "claude-sonnet-5-5", attempts: 3, cost: 0),
            Totals("extract-listing", "anthropic", "claude-sonnet-5-5", attempts: 2, cost: 0),
        ];
        var prices = new FakePrices(Price("claude-haiku-5-5", Start.AddMonths(-1)), Price("claude-sonnet-5-5", Start), Price("claude-sonnet-5-5", priced));
        var warnings = new Warnings();
        using var host = Build(log, options => options.LimitUsd = 10m, prices: prices, warnings: warnings);

        (await host.Budget.ReadAsync()).UnpricedCalls.Should().Be(5);
        host.Clock.Advance(TimeSpan.FromDays(3));
        (await host.Budget.ReadAsync()).UnpricedCalls.Should().Be(5, "they are as free on a later day of the same window");
        host.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 0, 0, 5, TimeSpan.Zero));
        (await host.Budget.ReadAsync()).UnpricedCalls.Should().Be(0, "the next window's spend has a price for every call");

        warnings.Messages.Should().BeEmpty("the model has a price now");
    }

    [Fact]
    public async Task Read_ShouldNotKnowTheUnpricedCalls_WhenTheLogRefusesTheEarlierPeriod()
    {
        var log = new FakeLog(Totals("post-tags", "anthropic", "claude-sonnet-5-5", attempts: 9, cost: 20_000)) { RefusedUntil = Start.AddHours(-1) };
        using var host = Build(log, options => options.LimitUsd = 10m, prices: new FakePrices(Price("claude-sonnet-5-5", Start.AddHours(-1))));

        var reading = await host.Budget.ReadAsync();

        reading.UnpricedCalls.Should().BeNull();
        reading.SpentMicroUsd.Should().Be(20_000, "the spend was read");
    }

    [Fact]
    public async Task Read_ShouldReuseAReading_ForTheRefreshInterval()
    {
        var log = new FakeLog(Totals("post-tags", "anthropic", "claude-haiku-5-5", 1, 1_000));
        using var host = Build(log, options => options.LimitUsd = 10m);

        (await host.Budget.ReadAsync()).SpentMicroUsd.Should().Be(1_000);
        log.Totals = [Totals("post-tags", "anthropic", "claude-haiku-5-5", 2, 9_000_000)];
        host.Clock.Advance(TimeSpan.FromSeconds(59));
        (await host.Budget.ReadAsync()).SpentMicroUsd.Should().Be(1_000, "a poll inside the interval reads memory");
        log.Queries.Should().HaveCount(1);

        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var next = await host.Budget.ReadAsync();

        next.SpentMicroUsd.Should().Be(9_000_000);
        next.Status.Should().Be(BudgetStatus.Soft);
        log.Queries.Should().HaveCount(2);
    }

    [Fact]
    public async Task Read_ShouldShareOneRefresh_BetweenWorkersThatPollTogether()
    {
        var log = new FakeLog(Totals("post-tags", "anthropic", "claude-haiku-5-5", 1, 1_000));
        using var host = Build(log, options => options.LimitUsd = 10m);

        var readings = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => host.Budget.ReadAsync()));

        readings.Should().OnlyContain(reading => reading.SpentMicroUsd == 1_000);
        log.Queries.Should().HaveCount(1);
    }

    [Fact]
    public async Task Read_ShouldMoveToTheNextWindow_WhenTheMonthTurns()
    {
        var log = new FakeLog(Totals("post-tags", "anthropic", "claude-haiku-5-5", 9, 12_000_000));
        using var host = Build(log, options => options.LimitUsd = 10m);
        (await host.Budget.ReadAsync()).Status.Should().Be(BudgetStatus.Hard);

        host.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 0, 0, 5, TimeSpan.Zero));
        log.Totals = [];
        var december = await host.Budget.ReadAsync();

        december.Status.Should().Be(BudgetStatus.Open);
        december.WindowStartUtc.Should().Be(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        log.Queries[^1].FromUtc.Should().Be(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Read_ShouldCountFromSinceUtc_AndAskNothingOfALogThatHasNotStartedYet()
    {
        var log = new FakeLog(Totals("post-tags", "anthropic", "claude-haiku-5-5", 1, 2_500_000));
        using var oneOff = Build(log, options => { options.LimitUsd = 10m; options.SinceUtc = Start.AddDays(-12); });

        var reading = await oneOff.Budget.ReadAsync();

        reading.WindowStartUtc.Should().Be(Start.AddDays(-12));
        reading.WindowEndUtc.Should().BeNull();
        reading.ProjectedMicroUsd.Should().BeNull();
        log.Queries.Should().ContainSingle().Which.FromUtc.Should().Be(Start.AddDays(-12));

        var later = new FakeLog(Totals("post-tags", "anthropic", "claude-haiku-5-5", 1, 2_500_000));
        using var future = Build(later, options => { options.LimitUsd = 10m; options.SinceUtc = Start.AddDays(5); });
        var notYet = await future.Budget.ReadAsync();

        notYet.Status.Should().Be(BudgetStatus.Open);
        notYet.SpentMicroUsd.Should().Be(0);
        later.Queries.Should().BeEmpty("the log accepts no period that ends before it starts");
    }

    [Fact]
    public async Task Read_ShouldBeOff_WithoutALimit_AndStillShowTheSpend()
    {
        var log = new FakeLog(Totals("post-tags", "anthropic", "claude-haiku-5-5", 1, 700));
        using var host = Build(log);

        var reading = await host.Budget.ReadAsync();

        reading.Status.Should().Be(BudgetStatus.Off);
        reading.LimitMicroUsd.Should().BeNull();
        reading.SpentMicroUsd.Should().Be(700);
    }

    [Fact]
    public async Task Read_ShouldBeOff_WhenTheHostComposesNoInferenceLog()
    {
        using var host = Build(log: null, options => options.LimitUsd = 10m);

        var reading = await host.Budget.ReadAsync();

        reading.Status.Should().Be(BudgetStatus.Off);
        reading.SpentMicroUsd.Should().Be(0);
    }

    [Fact]
    public async Task Read_ShouldBeOff_WhenTheHostComposesTheLogButNoRunner()
    {
        var log = new FakeLog(Totals("post-tags", "anthropic", "claude-haiku-5-5", 1, 700));
        using var host = Build(log, options => options.LimitUsd = 10m, runner: false);

        var reading = await host.Budget.ReadAsync();

        reading.Status.Should().Be(BudgetStatus.Off, "with shared AI off nothing calls a model, so nothing needs guarding");
        log.Queries.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Read_ShouldKeepTheLastGoodReading_WhenARefreshFails(bool throws)
    {
        var log = new FakeLog(Totals("post-tags", "anthropic", "claude-haiku-5-5", 3, 8_500_000));
        using var host = Build(log, options => options.LimitUsd = 10m);
        var good = await host.Budget.ReadAsync();

        good.Status.Should().Be(BudgetStatus.Soft);

        log.Break(throws);
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        var kept = await host.Budget.ReadAsync();

        kept.Should().BeSameAs(good);
        kept.ReadAtUtc.Should().Be(Start, "the reading keeps its own time");
        log.Queries.Should().HaveCount(2);
        (await host.Budget.ReadAsync()).Should().BeSameAs(good);
        log.Queries.Should().HaveCount(2, "a failed read is retried after the interval, not on every poll");

        log.Mend();
        log.Totals = [Totals("post-tags", "anthropic", "claude-haiku-5-5", 4, 10_500_000)];
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        (await host.Budget.ReadAsync()).Status.Should().Be(BudgetStatus.Hard);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Read_ShouldFailClosedAtHard_WhenTheLogCannotBeReadAndNothingWasRead(bool throws)
    {
        var log = new FakeLog();
        log.Break(throws);
        using var host = Build(log, options => options.LimitUsd = 10m);

        var reading = await host.Budget.ReadAsync();

        reading.Status.Should().Be(BudgetStatus.Hard);
        reading.HasReadFailed.Should().BeTrue();

        log.Mend();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var recovered = await host.Budget.ReadAsync();

        recovered.Status.Should().Be(BudgetStatus.Open);
        recovered.HasReadFailed.Should().BeFalse();
    }

    [Fact]
    public async Task Read_ShouldStayOff_WhenTheLogCannotBeReadAndNoLimitIsSet()
    {
        var log = new FakeLog();
        log.Break(throws: true);
        using var host = Build(log);

        var reading = await host.Budget.ReadAsync();

        reading.Status.Should().Be(BudgetStatus.Off);
        reading.HasReadFailed.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Read_ShouldWriteOneLine_WhenAReadFails(bool throws)
    {
        var log = new FakeLog();
        log.Break(throws);
        var logger = new FakeLogger<ProcessingBudget>();
        using var host = BuildLogging(log, options => options.LimitUsd = 10m, runner: true, prices: null, warnings: null, logger);

        await host.Budget.ReadAsync();

        var record = logger.Collector.GetSnapshot().Should().ContainSingle().Which;
        record.Id.Id.Should().Be(1203);
        record.Level.Should().Be(LogLevel.Warning);
        record.Exception.Should().BeNull("an exception's message can hold input");
    }

    [Theory]
    [InlineData(null, 1201)]
    [InlineData(10, 1203)]
    public async Task Read_ShouldWarnOnceAtTheStartOfAStreak_WithALimitOrWithoutOne(int? limit, int eventId)
    {
        var log = new FakeLog();
        log.Break(throws: true);
        var logger = new FakeLogger<ProcessingBudget>();
        using var host = BuildLogging(log, options => options.LimitUsd = limit, runner: true, prices: null, warnings: null, logger);

        await FailThreeReadsAsync(host, log);

        logger.Collector.GetSnapshot().Select(record => (record.Id.Id, record.Level)).Should().Equal((eventId, LogLevel.Warning));

        log.Mend();
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        await host.Budget.ReadAsync();

        logger.Collector.GetSnapshot().Should().ContainSingle(record => record.Id.Id == 1207).Which.Message.Should().Contain("after 3 failed reads");

        log.Break(throws: true);
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        await FailThreeReadsAsync(host, log);

        // The last good reading is kept only where a limit makes it matter.
        logger.Collector.GetSnapshot().Where(record => record.Level == LogLevel.Warning).Select(record => record.Id.Id)
            .Should().Equal(eventId, limit is null ? eventId : 1202);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(16)]
    public async Task Reserve_ShouldLetParallelCallsPassTheLimitByOneCallAtMost(int callers)
    {
        const long Cost = 100_000;
        var gate = new Lock();
        long logged = 90 * Cost;
        var log = new FakeLog(Totals("sort", "a", "m", attempts: 90, cost: logged));
        // The limit falls between two calls, and the reading taken here is never refreshed: the clock stands still.
        using var host = Build(log, options => options.LimitUsd = 10.05m);
        await host.Budget.ReadAsync();

        await Task.WhenAll(Enumerable.Range(0, callers).Select(_ => Task.Run(async () =>
        {
            while (await host.Budget.ReserveAsync("sort") is { } call)
                using (call)
                {
                    await Task.Yield();
                    lock (gate)
                        logged += Cost;
                    call.Settle(Cost);
                }
        })));

        logged.Should().Be(101 * Cost, "the call that crosses the limit is the last one, however many run beside it");
        (await host.Budget.ReadAsync()).Status.Should().Be(BudgetStatus.Hard);
        log.Queries.Should().ContainSingle();
    }

    [Fact]
    public async Task Reserve_ShouldWaitWhileTheCallsInFlightFillWhatIsLeft()
    {
        var log = new FakeLog(Totals("sort", "a", "m", attempts: 9, cost: 9_000_000));
        using var host = Build(log, options => options.LimitUsd = 10m);
        var first = await host.Budget.ReserveAsync("sort");

        first!.ExpectedMicroUsd.Should().Be(1_000_000);
        var second = host.Budget.ReserveAsync("sort");
        second.IsCompleted.Should().BeFalse("the call in flight is expected to take the rest");
        (await host.Budget.ReadAsync()).Status.Should().Be(BudgetStatus.Soft, "a hold is not a spend");

        first.Settle(400_000);
        var admitted = await second;

        admitted.Should().NotBeNull("the call cost less than expected");
        var third = host.Budget.ReserveAsync("sort");
        admitted!.Settle(700_000);

        (await third).Should().BeNull("the limit is reached now");
        (await host.Budget.ReadAsync()).Should().BeEquivalentTo(new { Status = BudgetStatus.Hard, SpentMicroUsd = 10_100_000L });
    }

    [Fact]
    public async Task Reserve_ShouldGiveTheHoldBack_WhenTheCallFailsOrIsCancelled()
    {
        var log = new FakeLog(Totals("sort", "a", "m", attempts: 9, cost: 9_000_000));
        using var host = Build(log, options => options.LimitUsd = 10m);

        foreach (var failure in new Exception[] { new InvalidOperationException(), new OperationCanceledException() })
        {
            Task<BudgetReservation?>? waiting = null;
            await FluentActions.Awaiting(async () =>
            {
                using var call = await host.Budget.ReserveAsync("sort");
                waiting = host.Budget.ReserveAsync("sort");
                waiting.IsCompleted.Should().BeFalse();
                throw failure;
            }).Should().ThrowAsync<Exception>();

            using var next = await waiting!;
            next.Should().NotBeNull();
        }
        (await host.Budget.ReadAsync()).SpentMicroUsd.Should().Be(9_000_000, "a call that never answered cost nothing");
    }

    [Fact]
    public async Task Reserve_ShouldStopWaiting_WhenTheWaitIsCancelled_AndHoldNothingForIt()
    {
        var log = new FakeLog(Totals("sort", "a", "m", attempts: 9, cost: 9_000_000));
        using var host = Build(log, options => options.LimitUsd = 10m);
        using var cancel = new CancellationTokenSource();
        var first = await host.Budget.ReserveAsync("sort");
        var waiting = host.Budget.ReserveAsync("sort", cancel.Token);

        cancel.Cancel();

        await FluentActions.Awaiting(() => waiting).Should().ThrowAsync<OperationCanceledException>();
        first!.Dispose();
        var next = host.Budget.ReserveAsync("sort");
        next.IsCompleted.Should().BeTrue("neither the ended call nor the cancelled wait holds anything");
        (await next).Should().NotBeNull();
    }

    [Fact]
    public async Task Read_ShouldCountSettledCallsAtOnce_AndOnceWhenTheLogIsSummedAgain()
    {
        var log = new FakeLog(Totals("sort", "a", "m", attempts: 7, cost: 7_000_000));
        using var host = Build(log, options => options.LimitUsd = 10m);
        (await host.Budget.ReadAsync()).Status.Should().Be(BudgetStatus.Open);
        var call = await host.Budget.ReserveAsync("sort");

        call!.Settle(1_500_000);
        call.Settle(1_500_000);
        call.Dispose();

        (await host.Budget.ReadAsync()).Should().BeEquivalentTo(new { Status = BudgetStatus.Soft, SpentMicroUsd = 8_500_000L, ReadAtUtc = Start });
        log.Queries.Should().ContainSingle("the state moves without another sum");

        log.Totals = [Totals("sort", "a", "m", attempts: 8, cost: 8_500_000)];
        host.Clock.Advance(TimeSpan.FromMinutes(1));

        (await host.Budget.ReadAsync()).SpentMicroUsd.Should().Be(8_500_000, "the log holds the call now");
    }

    [Fact]
    public async Task Read_ShouldKeepCountingSettledCalls_WhileTheLogCannotBeRead()
    {
        var log = new FakeLog(Totals("sort", "a", "m", attempts: 9, cost: 9_000_000));
        using var host = Build(log, options => options.LimitUsd = 10m);
        (await host.Budget.ReserveAsync("sort"))!.Settle(600_000);
        log.Break(throws: true);
        host.Clock.Advance(TimeSpan.FromMinutes(2));

        (await host.Budget.ReadAsync()).SpentMicroUsd.Should().Be(9_600_000);
        (await host.Budget.ReserveAsync("sort"))!.Settle(600_000);

        (await host.Budget.ReserveAsync("sort")).Should().BeNull("the kept reading and the calls since reach the limit");
    }

    [Fact]
    public async Task Reserve_ShouldRefuse_WhenNothingCouldBeRead()
    {
        var log = new FakeLog();
        log.Break(throws: false);
        using var host = Build(log, options => options.LimitUsd = 10m);

        (await host.Budget.ReserveAsync("sort")).Should().BeNull();
    }

    [Fact]
    public async Task Reserve_ShouldStartAfresh_WhenTheWindowTurns()
    {
        var log = new FakeLog(Totals("sort", "a", "m", attempts: 9, cost: 9_000_000));
        using var host = Build(log, options => options.LimitUsd = 10m);
        (await host.Budget.ReserveAsync("sort"))!.Settle(1_000_000);
        (await host.Budget.ReserveAsync("sort")).Should().BeNull();

        host.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        log.Totals = [];

        (await host.Budget.ReserveAsync("sort")).Should().NotBeNull();
        (await host.Budget.ReadAsync()).Should().BeEquivalentTo(new { Status = BudgetStatus.Open, SpentMicroUsd = 0L });
    }

    [Fact]
    public async Task Reserve_ShouldHoldAndCountNothing_WithoutALimit()
    {
        var log = new FakeLog(Totals("sort", "a", "m", attempts: 9, cost: 9_000_000));
        using var host = Build(log);

        var call = await host.Budget.ReserveAsync("sort");
        call!.Settle(1_000_000);

        call.ExpectedMicroUsd.Should().Be(0);
        (await host.Budget.ReadAsync()).Should().BeEquivalentTo(new { Status = BudgetStatus.Off, SpentMicroUsd = 9_000_000L });
    }

    [Theory]
    [InlineData(BudgetStatus.Soft, true)]
    [InlineData(BudgetStatus.Hard, false)]
    public async Task Reserve_ShouldFollowTheState_ForAGuardThatOnlyReads(BudgetStatus status, bool isAdmitted)
    {
        IProcessingBudget guard = new ReadOnlyGuard(status);

        ((await guard.ReserveAsync("sort")) is not null).Should().Be(isAdmitted);
    }

    [Fact]
    public async Task Read_ShouldNotSwallowACancelledCall()
    {
        var log = new FakeLog();
        log.Cancel();
        using var host = Build(log, options => options.LimitUsd = 10m);

        await FluentActions.Awaiting(() => host.Budget.ReadAsync()).Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_000_001)]
    public void Options_ShouldRefuseALimitOutsideItsRange(decimal limit)
    {
        Failures(options => options.LimitUsd = limit).Should().ContainSingle().Which.Should().Contain("LimitUsd");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(1.01)]
    public void Options_ShouldRefuseASoftShareOutsideZeroToOne(double share)
    {
        Failures(options => options.SoftShare = (decimal)share).Should().ContainSingle().Which.Should().Contain("SoftShare");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    [InlineData(-1)]
    public void Options_ShouldRefuseACycleStartDayOutsideOneToTwentyEight(int day)
    {
        Failures(options => options.CycleStartDay = day).Should().ContainSingle().Which.Should().Contain("CycleStartDay");
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:05")]
    [InlineData("01:00:01")]
    public void Options_ShouldRefuseARefreshIntervalOfNoTimeOrOverAnHour(string interval)
    {
        Failures(options => options.RefreshInterval = TimeSpan.Parse(interval)).Should().ContainSingle().Which.Should().Contain("RefreshInterval");
    }

    [Fact]
    public void Options_ShouldAcceptTheBoundsAndTheDefaults()
    {
        Failures(_ => { }).Should().BeEmpty();
        Failures(options => { options.LimitUsd = 200m; options.SoftShare = 1m; options.CycleStartDay = 28; options.RefreshInterval = TimeSpan.FromHours(1); })
            .Should().BeEmpty();
        Failures(options => options.SinceUtc = Start).Should().BeEmpty();
    }

    [Fact]
    public void Registration_ShouldAddTheRulesOnce_WhateverHowManyPassesRegisterTheGuard()
    {
        var services = new ServiceCollection();
        services.AddProcessingBudget(Section);
        services.AddProcessingBudget(Section);
        services.AddProcessingBudget(Section).Configure(options => options.CycleStartDay = 40);
        using var provider = services.BuildServiceProvider();

        FluentActions.Invoking(() => provider.GetRequiredService<IOptions<ProcessingBudgetOptions>>().Value)
            .Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle();
        services.Count(descriptor => descriptor.ServiceType == typeof(IProcessingBudget)).Should().Be(1);
    }

    /// <summary>Reads three times, two minutes apart, so that each read asks the log.</summary>
    private static async Task FailThreeReadsAsync(Host host, FakeLog log)
    {
        int asked = log.Queries.Count;
        await host.Budget.ReadAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        await host.Budget.ReadAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        await host.Budget.ReadAsync();

        log.Queries.Should().HaveCount(asked + 3);
    }

    private static IReadOnlyCollection<string> Failures(Action<ProcessingBudgetOptions> change)
    {
        var services = new ServiceCollection();
        services.AddProcessingBudget(Section).Configure(change);
        using var provider = services.BuildServiceProvider();

        try
        {
            _ = provider.GetRequiredService<IOptions<ProcessingBudgetOptions>>().Value;
            return [];
        }
        catch (OptionsValidationException invalid)
        {
            return [.. invalid.Failures];
        }
    }

    private static InferenceTotals Totals(
        string useCase,
        string provider,
        string model,
        long attempts,
        long cost)
    {
        return new()
        {
            UseCase = useCase, Provider = provider, Model = model, Attempts = attempts, CostMicroUsd = cost,
        };
    }

    private static ModelPriceModel Price(string model, DateTimeOffset from)
    {
        return new()
        {
            Provider = "anthropic", Model = model, EffectiveFromUtc = from, InputPerMTokMicroUsd = 100_000, OutputPerMTokMicroUsd = 500_000,
        };
    }

    /// <summary>Builds the guard; a log gets a runner (AI on) unless <paramref name="runner"/> is false.</summary>
    private static Host Build(
        FakeLog? log = null,
        Action<ProcessingBudgetOptions>? configure = null,
        bool runner = true,
        IModelPricesBroker? prices = null,
        Warnings? warnings = null)
    {
        return BuildLogging(log, configure, runner, prices, warnings, logger: null);
    }

    /// <summary>Builds the guard as <c>Build</c> does, writing to the given logger.</summary>
    private static Host BuildLogging(
        FakeLog? log,
        Action<ProcessingBudgetOptions>? configure,
        bool runner,
        IModelPricesBroker? prices,
        Warnings? warnings,
        ILogger<ProcessingBudget>? logger)
    {
        var clock = new TestClock(Start);
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        if (logger is not null)
            services.AddSingleton(logger);
        if (log is not null)
        {
            services.AddScoped<IInferencesBroker>(_ => log);
            if (runner)
                services.AddSingleton<IAiRunner, StubRunner>();
        }
        if (prices is not null)
            services.AddSingleton(prices);
        if (warnings is not null)
            services.AddLogging(logging => logging.AddProvider(warnings));
        services.AddProcessingBudget(Section).Configure(options => configure?.Invoke(options));
        var provider = services.BuildServiceProvider(validateScopes: true);
        return new Host(provider, clock);
    }

    private sealed class Host(ServiceProvider provider, TestClock clock) : IDisposable
    {
        internal IProcessingBudget Budget { get; } = provider.GetRequiredService<IProcessingBudget>();
        internal TestClock Clock { get; } = clock;

        public void Dispose()
        {
            provider.Dispose();
        }
    }

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            return _now.Ticks;
        }

        internal void Advance(TimeSpan by)
        {
            _now += by;
        }

        internal void SetUtcNow(DateTimeOffset value)
        {
            _now = value;
        }
    }

    private sealed class ReadOnlyGuard(BudgetStatus status) : IProcessingBudget
    {
        public Task<BudgetReading> ReadAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new BudgetReading { Status = status, WindowStartUtc = Start, SpentMicroUsd = 0, ReadAtUtc = Start });
        }
    }

    private sealed class StubRunner : IAiRunner
    {
        public Task<Result<AiRunModel>> RunAsync(AiRunRequest request, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class FakePrices(params ModelPriceModel[] prices) : IModelPricesBroker
    {
        public Task<Result<IReadOnlyList<ModelPriceModel>>> ListAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Result<IReadOnlyList<ModelPriceModel>>.Ok(prices));
        }

        public Task<Result<ModelPriceModel>> PutAsync(ModelPriceModel price, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Keeps the text of every warning logged.</summary>
    private sealed class Warnings : ILoggerProvider, ILogger
    {
        internal List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName)
        {
            return this;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel == LogLevel.Warning;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
                Messages.Add(formatter(state, exception));
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeLog(params InferenceTotals[] totals) : IInferencesBroker
    {
        private readonly List<InferenceTotalsQuery> _queries = [];
        private Exception? _error;
        private bool _isRefusing;

        internal IReadOnlyList<InferenceTotals> Totals { get; set; } = totals;

        /// <summary>Gets the answers to reads that end at a time; others answer <see cref="Totals"/>.</summary>
        internal Dictionary<DateTimeOffset, IReadOnlyList<InferenceTotals>> TotalsUntil { get; } = [];

        /// <summary>Gets the end of the reads the log refuses.</summary>
        internal DateTimeOffset? RefusedUntil { get; init; }

        internal IReadOnlyList<InferenceTotalsQuery> Queries => _queries;

        /// <summary>Makes every read fail: with an exception, or with a failed result.</summary>
        internal void Break(bool throws)
        {
            _error = throws ? new InvalidOperationException("The database is down.") : null;
            _isRefusing = !throws;
        }

        /// <summary>Makes every read throw a cancellation.</summary>
        internal void Cancel()
        {
            _error = new OperationCanceledException();
        }

        /// <summary>Makes reads answer again.</summary>
        internal void Mend()
        {
            _error = null;
            _isRefusing = false;
        }

        public Task<Result<IReadOnlyList<InferenceTotals>>> TotalsAsync(InferenceTotalsQuery query, CancellationToken cancellationToken = default)
        {
            _queries.Add(query);

            if (_error is not null)
                return Task.FromException<Result<IReadOnlyList<InferenceTotals>>>(_error);

            return Task.FromResult(_isRefusing || query.ToUtc == RefusedUntil
                ? Result<IReadOnlyList<InferenceTotals>>.Fail(AppErrorFactory.Conflict("The log is unavailable."))
                : Result<IReadOnlyList<InferenceTotals>>.Ok(TotalsUntil.GetValueOrDefault(query.ToUtc, Totals)));
        }

        public Task<Result<IReadOnlyList<InferenceModel>>> ListAsync(InferenceQuery query, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<Result<int>> ForgetSubjectAsync(
            string subject,
            IReadOnlyList<string>? scopes,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}
