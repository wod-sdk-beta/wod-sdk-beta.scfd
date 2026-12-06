namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Represents an inferred cadence: its name, how sure it is, 0 to 1, and its period in days when it has one.</summary>
internal sealed record CadenceEstimate(string Cadence, decimal Confidence, int? PeriodDays);

/// <summary>Infers how often an event runs from its stated starts and predicts its next run.</summary>
/// <remarks>
///   - two or more distinct stated starts are needed; fewer is <c>unknown</c>
///   - the median gap picks the period: ~365 days annual, ~182 semiannual, ~91 quarterly, ~30 monthly, each within its
///     configured tolerance; anything else is <c>irregular</c>
///   - confidence is the mean fit of every gap to that period (1 on the period, 0 at the tolerance's edge), scaled by
///     the sample: one gap counts ⅔, two ⅘, more approach 1
///   - the prediction is the last start plus the period in calendar units (a year, six months, three months, a month),
///     keeping the last run's length; once that date passes it moves one period on, and once that one passes too the
///     event predicts nothing
/// </remarks>
internal static class SubjectCadence
{
    private static readonly (string Cadence, int Days)[] Periods = [("annual", 365), ("semiannual", 182), ("quarterly", 91), ("monthly", 30)];

    /// <summary>Infers the cadence of <paramref name="starts"/>.</summary>
    /// <param name="starts">The stated starts of the event's real occurrences, in any order.</param>
    /// <param name="options">The tolerances.</param>
    internal static CadenceEstimate Infer(IEnumerable<DateOnly> starts, SubjectCadenceOptions options)
    {
        var dates = starts.Distinct().Order().ToArray();

        if (dates.Length < 2)
            return new("unknown", 0m, null);

        var gaps = dates.Zip(dates.Skip(1), (earlier, later) => later.DayNumber - earlier.DayNumber).ToArray();
        double median = Median(gaps);
        double sample = gaps.Length / (gaps.Length + 0.5);
        foreach (var (cadence, days) in Periods)
        {
            int tolerance = Tolerance(cadence, options);

            if (Math.Abs(median - days) > tolerance)
                continue;

            double fit = gaps.Average(gap => Math.Max(0, 1 - Math.Abs(gap - days) / (double)(tolerance + 1)));
            return new(cadence, Round(fit * sample), days);
        }

        return new("irregular", Round(sample), null);
    }

    /// <summary>Returns the next start after <paramref name="last"/> for a regular cadence, or null for another one.</summary>
    internal static DateOnly? Next(DateOnly last, string cadence) => Step(last, cadence, 1);

    /// <summary>Returns the start to predict after <paramref name="last"/> as of <paramref name="today"/>: the next start when
    /// it is today or later, the one after it when only the next has passed, and null once both have passed or the cadence
    /// is not regular.</summary>
    /// <param name="last">The last real run's start.</param>
    /// <param name="cadence">The inferred cadence.</param>
    /// <param name="today">The UTC date the prediction is made on.</param>
    internal static DateOnly? Predict(DateOnly last, string cadence, DateOnly today)
    {
        if (Step(last, cadence, 1) is not { } next)
            return null;
        if (next >= today)
            return next;

        return Step(last, cadence, 2) is { } following && following >= today ? following : null;
    }

    /// <summary>Whether a cadence predicts: regular, and at least as sure as the configured confidence.</summary>
    internal static bool CanPredict(CadenceEstimate estimate, SubjectCadenceOptions options) =>
        estimate.PeriodDays is not null && (double)estimate.Confidence >= options.PredictMinConfidence;

    private static DateOnly? Step(DateOnly last, string cadence, int periods) => cadence switch
    {
        "annual" => last.AddYears(periods),
        "semiannual" => last.AddMonths(6 * periods),
        "quarterly" => last.AddMonths(3 * periods),
        "monthly" => last.AddMonths(periods),
        _ => null,
    };

    private static int Tolerance(string cadence, SubjectCadenceOptions options) => cadence switch
    {
        "annual" => options.AnnualDays,
        "semiannual" => options.SemiannualDays,
        "quarterly" => options.QuarterlyDays,
        _ => options.MonthlyDays,
    };

    private static double Median(int[] values)
    {
        var sorted = values.Order().ToArray();
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2.0;
    }

    private static decimal Round(double value) => Math.Round((decimal)Math.Clamp(value, 0, 1), 3, MidpointRounding.AwayFromZero);
}
