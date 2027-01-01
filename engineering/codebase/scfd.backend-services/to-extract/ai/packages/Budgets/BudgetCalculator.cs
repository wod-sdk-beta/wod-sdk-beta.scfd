using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Prices;

namespace WoD.Sdk.Beta.Be.Ai.Budgets;

/// <summary>Holds the guard's arithmetic: the window, the state at a spend and the projection, with no I/O.</summary>
internal static class BudgetCalculator
{
    private const decimal MicroPerUsd = 1_000_000m;

    /// <summary>Resolves the window a time falls in: from <c>SinceUtc</c>, else the cycle's month.</summary>
    /// <param name="options">The guard's settings.</param>
    /// <param name="now">The time to place.</param>
    internal static BudgetWindow Window(ProcessingBudgetOptions options, DateTimeOffset now)
    {
        if (options.SinceUtc is { } since)
            return new BudgetWindow(since.ToUniversalTime(), null);

        var utc = now.ToUniversalTime();
        var thisCycle = new DateTimeOffset(utc.Year, utc.Month, Math.Clamp(options.CycleStartDay, 1, 28), 0, 0, 0, TimeSpan.Zero);
        var start = utc >= thisCycle ? thisCycle : thisCycle.AddMonths(-1);
        return new BudgetWindow(start, start.AddMonths(1));
    }

    /// <summary>Names the state a spend is in: off, open, soft or hard.</summary>
    /// <param name="spentMicroUsd">The spend in the window.</param>
    /// <param name="limitMicroUsd">The hard cap, or none.</param>
    /// <param name="softMicroUsd">The soft threshold, or none.</param>
    internal static BudgetStatus Classify(
        long spentMicroUsd,
        long? limitMicroUsd,
        long? softMicroUsd)
    {
        if (limitMicroUsd is not { } limit)
            return BudgetStatus.Off;
        if (spentMicroUsd >= limit)
            return BudgetStatus.Hard;

        return softMicroUsd is { } soft && spentMicroUsd >= soft ? BudgetStatus.Soft : BudgetStatus.Open;
    }

    /// <summary>Projects the monthly window's spend at the pace so far.</summary>
    /// <param name="spentMicroUsd">The spend in the window.</param>
    /// <param name="window">The window.</param>
    /// <param name="now">The time of the reading.</param>
    /// <returns>The projected spend; none for a window with no end, or before any time has passed in it.</returns>
    internal static long? Projection(
        long spentMicroUsd,
        BudgetWindow window,
        DateTimeOffset now)
    {
        if (window.End is not { } end || now <= window.Start)
            return null;
        if (spentMicroUsd <= 0)
            return 0;

        decimal ratio = (decimal)(end - window.Start).Ticks / (now - window.Start).Ticks;
        return ratio > long.MaxValue / (decimal)spentMicroUsd
            ? long.MaxValue
            : (long)Math.Round(spentMicroUsd * ratio, MidpointRounding.AwayFromZero);
    }

    /// <summary>Converts a USD amount to micro-USD.</summary>
    /// <param name="usd">The amount.</param>
    internal static long Micro(decimal usd)
    {
        return (long)Math.Round(usd * MicroPerUsd, MidpointRounding.AwayFromZero);
    }

    /// <summary>Turns the log's per use case and model sums into rows.</summary>
    /// <param name="totals">The sums the inference log answered.</param>
    internal static IReadOnlyList<BudgetUsageModel> Rows(IEnumerable<InferenceTotals> totals)
    {
        return [.. totals.Select(total => new BudgetUsageModel
        {
            UseCase = total.UseCase, Model = $"{total.Provider}/{total.Model}", Attempts = total.Attempts, CostMicroUsd = total.CostMicroUsd,
        })];
    }

    /// <summary>Returns when each model's first price takes effect; a model without a price is left out.</summary>
    /// <param name="prices">Every price row of the AI module.</param>
    internal static IReadOnlyDictionary<string, DateTimeOffset> FirstPrices(IEnumerable<ModelPriceModel> prices)
    {
        return prices.GroupBy(price => $"{price.Provider}/{price.Model}", StringComparer.Ordinal)
            .ToDictionary(model => model.Key, model => model.Min(price => price.EffectiveFromUtc), StringComparer.Ordinal);
    }

    /// <summary>Returns each model of the rows that has no price in effect, with its attempts.</summary>
    /// <param name="rows">The window's attempts and cost per use case and model.</param>
    /// <param name="firstPrices">When each model's first price takes effect.</param>
    /// <param name="now">The time of the reading.</param>
    internal static IReadOnlyList<(string Model, long Calls)> Unpriced(
        IEnumerable<BudgetUsageModel> rows,
        IReadOnlyDictionary<string, DateTimeOffset> firstPrices,
        DateTimeOffset now)
    {
        return [.. rows
            .Where(row => !firstPrices.TryGetValue(row.Model, out var from) || from > now)
            .GroupBy(row => row.Model)
            .Select(model => (model.Key, model.Sum(row => row.Attempts)))];
    }

    /// <summary>Adds the cost of calls settled since a reading's sum, with the state at that spend.</summary>
    /// <param name="reading">The reading; itself returned when nothing was settled.</param>
    /// <param name="settledMicroUsd">The cost to add.</param>
    internal static BudgetReading WithSettled(BudgetReading reading, long settledMicroUsd)
    {
        if (settledMicroUsd == 0)
            return reading;

        long spent = reading.SpentMicroUsd + settledMicroUsd;
        bool isGuarding = reading is { Status: not BudgetStatus.Off, HasReadFailed: false };
        return reading with
        {
            SpentMicroUsd = spent, Status = isGuarding ? Classify(spent, reading.LimitMicroUsd, reading.SoftMicroUsd) : reading.Status,
        };
    }

    /// <summary>Returns what a use case's next call is expected to cost: its dearest model's average per attempt.</summary>
    /// <param name="rows">The window's attempts and cost per use case and model.</param>
    /// <param name="useCase">The use case; one with no attempt yet takes the dearest average of any.</param>
    internal static long Expected(IReadOnlyList<BudgetUsageModel> rows, string useCase)
    {
        var own = rows.Where(row => row.UseCase == useCase && row.Attempts > 0).ToArray();
        return (own.Length > 0 ? own : rows.Where(row => row.Attempts > 0))
            .Select(row => (long)Math.Ceiling(row.CostMicroUsd / (decimal)row.Attempts)).DefaultIfEmpty(0).Max();
    }

    /// <summary>Builds the reading for a window's rows at a time.</summary>
    /// <param name="options">The guard's settings.</param>
    /// <param name="now">The time of the reading.</param>
    /// <param name="rows">The window's attempts and cost per use case and model.</param>
    internal static BudgetReading Compose(
        ProcessingBudgetOptions options,
        DateTimeOffset now,
        IReadOnlyList<BudgetUsageModel> rows)
    {
        var window = Window(options, now);
        long spent = rows.Sum(row => row.CostMicroUsd);
        long? limit = options.LimitUsd is { } usd ? Micro(usd) : null;
        long? soft = limit is { } cap ? (long)Math.Round(cap * options.SoftShare, MidpointRounding.AwayFromZero) : null;
        return new BudgetReading
        {
            Status = Classify(spent, limit, soft), WindowStartUtc = window.Start, WindowEndUtc = window.End, LimitMicroUsd = limit,
            SoftMicroUsd = soft, SpentMicroUsd = spent, ProjectedMicroUsd = Projection(spent, window, now), ReadAtUtc = now, Rows = rows,
        };
    }
}

/// <summary>Represents the span a spend is counted over.</summary>
/// <param name="Start">When the window starts (UTC, inclusive).</param>
/// <param name="End">When a monthly window ends (UTC); none for a window that never resets.</param>
internal readonly record struct BudgetWindow(DateTimeOffset Start, DateTimeOffset? End);
