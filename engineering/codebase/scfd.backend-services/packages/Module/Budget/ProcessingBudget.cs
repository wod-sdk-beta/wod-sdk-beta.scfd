using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Prices;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Sums the inference log over the current window, keeping the result for the refresh interval.</summary>
/// <remarks>Described in <c>packages/Module/Budget/budget.md</c>.</remarks>
internal sealed partial class ProcessingBudget(
    IOptions<ProcessingBudgetOptions> options,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<ProcessingBudget> logger) : IProcessingBudget
{
    private readonly SemaphoreSlim refresh = new(1, 1);
    private volatile Held? held;
    private BudgetReading? lastGood;
    private BudgetStatus? logged;
    // The models this process already warned about; touched under the refresh lock only.
    private readonly HashSet<string> warned = new(StringComparer.Ordinal);
    // Touched under the refresh lock only.
    private readonly FailureStreak readFailures = new(new UtcClock(time));

    /// <inheritdoc />
    public async Task<BudgetReading> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (held is { } hit && time.GetUtcNow() < hit.ExpiresAtUtc)
            return hit.Reading;

        await refresh.WaitAsync(cancellationToken);

        try
        {
            var now = time.GetUtcNow();

            if (held is { } fresh && now < fresh.ExpiresAtUtc)
                return fresh.Reading;

            var reading = await ComputeAsync(now, cancellationToken);
            held = new Held(reading, now + options.Value.RefreshInterval);
            Log(reading);
            return reading;
        }
        finally
        {
            refresh.Release();
        }
    }

    private async Task<BudgetReading> ComputeAsync(DateTimeOffset now, CancellationToken ct)
    {
        var settings = options.Value;
        await using var scope = scopes.CreateAsyncScope();

        // Without the runner (shared AI off) nothing calls a model, so the guard stays off.
        if (scope.ServiceProvider.GetService<IAiRunner>() is null
            || scope.ServiceProvider.GetService<IInferencesBroker>() is not { } inferences)
            return BudgetCalculator.Compose(settings, now, []) with { Status = BudgetStatus.Off, ProjectedMicroUsd = null };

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
                    return Unreadable(settings, now, "the inference log refused the read");

                rows = BudgetCalculator.Rows(totals);
                if (readFailures.End() is { } recovery)
                    LogReadRecovered(recovery.FailureCount, (long)recovery.Elapsed.TotalMilliseconds);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                return Unreadable(settings, now, ExceptionNames.NameOf(error));
            }
        }

        var unpriced = await UnpricedCallsAsync(scope.ServiceProvider, inferences, start, rows, now, ct);
        var reading = BudgetCalculator.Compose(settings, now, rows) with { UnpricedCalls = unpriced };
        lastGood = reading;
        return reading;
    }

    /// <summary>Counts the attempts made while their model had no price; null when not known.</summary>
    /// <remarks>Warns once per model that still has none.</remarks>
    private async Task<long?> UnpricedCallsAsync(IServiceProvider services, IInferencesBroker inferences, DateTimeOffset start,
        IReadOnlyList<BudgetUsageModel> rows, DateTimeOffset now, CancellationToken ct)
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
                if (warned.Add(model))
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

    private BudgetReading Unreadable(ProcessingBudgetOptions settings, DateTimeOffset now, string why)
    {
        // The log is read about once a minute, as often as a streak repeats its line, so only the first is written.
        bool shouldWrite = readFailures.ShouldWrite(why) && readFailures.FailureCount == 1;

        if (settings.LimitUsd is null)
        {
            if (shouldWrite)
                LogReadFailedUnguarded(why);
            return BudgetCalculator.Compose(settings, now, []);
        }
        if (lastGood is { } good)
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
        var before = logged;
        logged = reading.Status;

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
    private partial void LogStatusChanged(LogLevel level, BudgetStatus status, decimal spentUsd, decimal? limitUsd, DateTimeOffset windowStartAtUtc);

    [LoggerMessage(EventId = 1205, Level = LogLevel.Warning,
        Message = "The AI model {ModelKey} has no price, so its calls count as free against the spend limit ({CallCount} so far)")]
    private partial void LogModelPriceMissed(string modelKey, long callCount);

    [LoggerMessage(EventId = 1206, Level = LogLevel.Warning, Message = "The AI spend guard could not read the model prices ({ExceptionType})")]
    private partial void LogPriceReadFailed(string exceptionType);

    [LoggerMessage(EventId = 1207, Level = LogLevel.Information,
        Message = "The AI spend guard reads the inference log again after {FailureCount} failed reads in {ElapsedMs}ms")]
    private partial void LogReadRecovered(int failureCount, long elapsedMs);
}
