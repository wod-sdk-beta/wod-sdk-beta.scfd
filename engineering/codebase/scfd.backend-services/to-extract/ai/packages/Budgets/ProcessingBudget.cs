using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Prices;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Ai.Budgets;

/// <summary>Sums the inference log over the current window, keeping the result for the refresh interval.</summary>
/// <remarks>Described in the package's <c>README.md</c>.</remarks>
internal sealed partial class ProcessingBudget(
    IOptions<ProcessingBudgetOptions> options,
    IServiceScopeFactory scopes,
    IUtcClock clock,
    ILogger<ProcessingBudget> logger) : IProcessingBudget
{
    private readonly SemaphoreSlim _refresh = new(1, 1);
    // The held reading and the costs around it change together, under this lock.
    private readonly Lock _gate = new();
    private Held? _held;
    // The cost of the calls settled since the held reading's sum began, and the hold of the calls in flight.
    private long _settledMicroUsd;
    private long _reservedMicroUsd;
    private TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    // The rest is touched under the refresh lock only.
    private BudgetReading? _lastGood;
    private BudgetStatus? _logged;
    private readonly HashSet<string> _warnedModels = new(StringComparer.Ordinal);
    private readonly FailureStreak _readFailures = new(clock);

    /// <inheritdoc />
    public async Task<BudgetReading> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (Current() is { } hit)
            return hit;

        await _refresh.WaitAsync(cancellationToken);

        try
        {
            if (Current() is { } fresh)
                return fresh;

            var now = clock.UtcNow;
            long summed;
            lock (_gate)
                summed = _settledMicroUsd;
            var (reading, isSummed) = await ComputeAsync(now, cancellationToken);
            Log(reading);

            lock (_gate)
            {
                // The runner logs a call before it answers, so the sum holds every call settled before it began.
                if (isSummed)
                    _settledMicroUsd -= summed;
                _held = new Held(reading, now + options.Value.RefreshInterval);
                return BudgetCalculator.WithSettled(reading, _settledMicroUsd);
            }
        }
        finally
        {
            _refresh.Release();
        }
    }

    /// <inheritdoc />
    public async Task<BudgetReservation?> ReserveAsync(string useCase, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(useCase);

        while (true)
        {
            var reading = await ReadAsync(cancellationToken);

            if (reading.Status == BudgetStatus.Hard)
                return null;
            if (reading.Status == BudgetStatus.Off || reading.LimitMicroUsd is not { } limit)
                return new BudgetReservation(0, ended: null);

            Task ended;
            lock (_gate)
            {
                long spent = _held!.Reading.SpentMicroUsd + _settledMicroUsd;
                // Calls settled since the reading reached the limit: the next read answers hard.
                if (spent >= limit)
                    continue;
                if (spent + _reservedMicroUsd < limit)
                {
                    long expected = BudgetCalculator.Expected(reading.Rows, useCase);
                    _reservedMicroUsd += expected;
                    return new BudgetReservation(expected, cost => End(expected, cost));
                }

                ended = _ended.Task;
            }

            await ended.WaitAsync(cancellationToken);
        }
    }

    /// <summary>Frees a call's hold, counts its cost and wakes the calls that wait for room.</summary>
    private void End(long expected, long cost)
    {
        TaskCompletionSource ended;
        lock (_gate)
        {
            _reservedMicroUsd -= expected;
            _settledMicroUsd += Math.Max(0, cost);
            ended = _ended;
            _ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        ended.SetResult();
    }

    /// <summary>Returns the held reading with the calls settled since; null when it is due again.</summary>
    private BudgetReading? Current()
    {
        lock (_gate)
            return _held is { } held && clock.UtcNow < held.ExpiresAtUtc ? BudgetCalculator.WithSettled(held.Reading, _settledMicroUsd) : null;
    }

    /// <summary>Sums the log; the flag tells a new sum from a reading kept or made up after a failed read.</summary>
    private async Task<(BudgetReading Reading, bool IsSummed)> ComputeAsync(DateTimeOffset now, CancellationToken ct)
    {
        var settings = options.Value;
        await using var scope = scopes.CreateAsyncScope();

        // Without the runner (shared AI off) nothing calls a model, so the guard stays off.
        if (scope.ServiceProvider.GetService<IAiRunner>() is null
            || scope.ServiceProvider.GetService<IInferencesBroker>() is not { } inferences)
            return (BudgetCalculator.Compose(settings, now, []) with { Status = BudgetStatus.Off, ProjectedMicroUsd = null }, true);

        var to = now.AddSeconds(1);
        var start = BudgetCalculator.Window(settings, now).Start;
        IReadOnlyList<BudgetUsageModel> rows = [];
        // A window that starts later (a future SinceUtc) has no spend and no period the log would accept.
        if (start < to)
        {
            try
            {
                if (await inferences.TotalsAsync(start, to, ct)
                    is not Result<IReadOnlyList<InferenceTotals>>.Success { Value: var totals })
                    return (Unreadable(settings, now, "the inference log refused the read"), false);

                rows = BudgetCalculator.Rows(totals);
                if (_readFailures.End() is { } recovery)
                    LogReadRecovered(recovery.FailureCount, (long)recovery.Elapsed.TotalMilliseconds);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                return (Unreadable(settings, now, ExceptionNames.NameOf(error)), false);
            }
        }

        var unpriced = await UnpricedCallsAsync(scope.ServiceProvider, inferences, start, rows, now, ct);
        var reading = BudgetCalculator.Compose(settings, now, rows) with { UnpricedCalls = unpriced };
        _lastGood = reading;
        return (reading, true);
    }

    /// <summary>Counts the attempts made while their model had no price; null when not known.</summary>
    /// <remarks>Warns once per model that still has none.</remarks>
    private async Task<long?> UnpricedCallsAsync(
        IServiceProvider services,
        IInferencesBroker inferences,
        DateTimeOffset start,
        IReadOnlyList<BudgetUsageModel> rows,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (services.GetService<IModelPricesBroker>() is not { } broker)
            return null;

        try
        {
            if (await broker.ListAsync(ct) is not Result<IReadOnlyList<ModelPriceModel>>.Success { Value: var prices })
                return null;

            var firstPrices = BudgetCalculator.FirstPrices(prices);
            var unpriced = BudgetCalculator.Unpriced(rows, firstPrices, now);

            foreach (var (model, calls) in unpriced)
                if (_warnedModels.Add(model))
                    LogModelPriceMissed(model, calls);

            long total = unpriced.Sum(model => model.Calls);
            // A price never changes a cost already logged, so the calls before a model's first price stay in the count.
            foreach (var priced in firstPrices.Where(price => price.Value > start && price.Value <= now && rows.Any(row => row.Model == price.Key))
                         .GroupBy(price => price.Value, price => price.Key))
            {
                if (await inferences.TotalsAsync(start, priced.Key, ct)
                    is not Result<IReadOnlyList<InferenceTotals>>.Success { Value: var earlier })
                    return null;

                total += BudgetCalculator.Rows(earlier).Where(row => priced.Contains(row.Model)).Sum(row => row.Attempts);
            }

            return total;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogPriceReadFailed(ExceptionNames.NameOf(error));
            return null;
        }
    }

    private BudgetReading Unreadable(
        ProcessingBudgetOptions settings,
        DateTimeOffset now,
        string why)
    {
        // The log is read about once a minute, as often as a streak repeats its line, so only the first is written.
        bool shouldWrite = _readFailures.ShouldWrite(why) && _readFailures.FailureCount == 1;

        if (settings.LimitUsd is null)
        {
            if (shouldWrite)
                LogReadFailedUnguarded(why);
            return BudgetCalculator.Compose(settings, now, []);
        }
        if (_lastGood is { } good)
        {
            if (shouldWrite)
                LogReadFailedReadingKept(why, good.ReadAtUtc);
            return good;
        }

        if (shouldWrite)
            LogReadFailedCallsHeld(why);
        return BudgetCalculator.Compose(settings, now, []) with { Status = BudgetStatus.Hard, HasReadFailed = true };
    }

    /// <summary>Logs each change of state, once: a worker polls every few seconds and must not repeat it.</summary>
    private void Log(BudgetReading reading)
    {
        var before = _logged;
        _logged = reading.Status;

        if (reading.HasReadFailed || before == reading.Status || before is null && reading.Status is BudgetStatus.Off or BudgetStatus.Open)
            return;

        var level = reading.Status is BudgetStatus.Soft or BudgetStatus.Hard ? LogLevel.Warning : LogLevel.Information;
        LogStatusChanged(level, reading.Status, reading.SpentUsd, reading.LimitUsd, reading.WindowStartUtc);
    }

    private sealed record Held(BudgetReading Reading, DateTimeOffset ExpiresAtUtc);

    [LoggerMessage(EventId = 1201, Level = LogLevel.Warning,
        Message = "The AI spend guard has no limit and could not read the inference log ({Reason}); the spend it shows is not known")]
    private partial void LogReadFailedUnguarded(string reason);

    [LoggerMessage(EventId = 1202, Level = LogLevel.Warning,
        Message = "The AI spend guard could not read the inference log ({Reason}); it keeps the reading of {ReadingAtUtc:u}")]
    private partial void LogReadFailedReadingKept(string reason, DateTimeOffset readingAtUtc);

    [LoggerMessage(EventId = 1203, Level = LogLevel.Warning, Message = "The AI spend guard could not read the inference log ({Reason}) "
        + "and has no earlier reading; it holds model calls back")]
    private partial void LogReadFailedCallsHeld(string reason);

    [LoggerMessage(EventId = 1204, Message = "The AI spend guard is {Status}: {SpentUsd} of {LimitUsd} USD spent since {WindowStartAtUtc:u}")]
    private partial void LogStatusChanged(
        LogLevel level,
        BudgetStatus status,
        decimal spentUsd,
        decimal? limitUsd,
        DateTimeOffset windowStartAtUtc);

    [LoggerMessage(EventId = 1205, Level = LogLevel.Warning,
        Message = "The AI model {ModelKey} has no price, so its calls count as free against the spend limit ({CallCount} so far)")]
    private partial void LogModelPriceMissed(string modelKey, long callCount);

    [LoggerMessage(EventId = 1206, Level = LogLevel.Warning, Message = "The AI spend guard could not read the model prices ({ExceptionType})")]
    private partial void LogPriceReadFailed(string exceptionType);

    [LoggerMessage(EventId = 1207, Level = LogLevel.Information,
        Message = "The AI spend guard reads the inference log again after {FailureCount} failed reads in {ElapsedMs}ms")]
    private partial void LogReadRecovered(int failureCount, long elapsedMs);
}
