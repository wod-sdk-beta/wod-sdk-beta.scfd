using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Observes the numeric Meta application quota on the SDK client's existing HTTP transport.</summary>
/// <remarks>Each reading is a metric; the log holds only the crossing of the pause threshold.</remarks>
internal sealed partial class InstagramQuotaHandler(InstagramQuotaState state, ILogger<InstagramQuotaHandler> logger)
    : DelegatingHandler
{
    private const int MaximumHeaderLength = 2048;
    private static readonly AsyncLocal<QuotaSample?> Current = new();
    private static readonly Meter Meter = new("WoD.Scfd.Instagram");
    private static readonly Gauge<int> Usage = Meter.CreateGauge<int>("scfd.instagram.quota.usage", "%",
        "Share of the Meta application quota in use, per limit, as the last answer reported it.");

    // The SDK returns its own diagnostic type. Keep the quota reading scoped to that single provider call.
    internal static async Task<(T Result, int? AppUsagePercent)> MeasureAsync<T>(Func<Task<T>> send)
    {
        QuotaSample? previous = Current.Value;
        var sample = new QuotaSample();
        Current.Value = sample;

        try
        {
            return (await send(), sample.HighestPercent);
        }
        finally
        {
            Current.Value = previous;
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
        if (response.Headers.TryGetValues("X-App-Usage", out var values)
            && values.FirstOrDefault() is { Length: > 0 and <= MaximumHeaderLength } value)
            Observe(value, (int)response.StatusCode);

        return response;
    }

    private void Observe(string value, int status)
    {
        try
        {
            using var document = JsonDocument.Parse(value, new JsonDocumentOptions { MaxDepth = 3 });
            var usage = document.RootElement;

            if (usage.ValueKind != JsonValueKind.Object)
                return;

            int? calls = Percentage(usage, "call_count");
            int? cpu = Percentage(usage, "total_cputime");
            int? time = Percentage(usage, "total_time");

            if (calls is null && cpu is null && time is null)
                return;

            int highest = Math.Max(calls ?? 0, Math.Max(cpu ?? 0, time ?? 0));
            if (Current.Value is { } sample)
                sample.HighestPercent = Math.Max(sample.HighestPercent ?? 0, highest);
            Activity.Current?.SetTag("instagram.quota.call_count_pct", calls)
                .SetTag("instagram.quota.cpu_time_pct", cpu)
                .SetTag("instagram.quota.total_time_pct", time);
            Record("call_count", calls);
            Record("cpu_time", cpu);
            Record("total_time", time);

            bool isOver = highest >= InstagramCollectionLimits.QuotaPausePercent;
            if (state.TryCross(isOver))
            {
                if (isOver)
                    LogQuotaReached(logger, highest, status, calls, cpu, time);
                else
                    LogQuotaRecovered(logger, highest, status);
            }
        }
        catch (JsonException)
        {
            // Quota telemetry is optional for a Graph response.
        }
    }

    private static void Record(string limit, int? percent)
    {
        if (percent is { } reading)
            Usage.Record(reading, new KeyValuePair<string, object?>("instagram.quota.limit", limit));
    }

    private static int? Percentage(JsonElement usage, string key)
    {
        return usage.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out int percent) && percent >= 0 ? percent : null;
    }

    private sealed class QuotaSample
    {
        internal int? HighestPercent { get; set; }
    }

    [LoggerMessage(EventId = 5102, Level = LogLevel.Warning, Message = "Meta app quota reached {UsagePercent}% on HTTP {HttpStatus} "
        + "(calls {CallCountPercent}, CPU {CpuTimePercent}, total time {TotalTimePercent}); requests pause")]
    private static partial void LogQuotaReached(
        ILogger logger,
        int usagePercent,
        int httpStatus,
        int? callCountPercent,
        int? cpuTimePercent,
        int? totalTimePercent);

    [LoggerMessage(EventId = 5103, Level = LogLevel.Information,
        Message = "Meta app quota is back to {UsagePercent}% on HTTP {HttpStatus}")]
    private static partial void LogQuotaRecovered(
        ILogger logger,
        int usagePercent,
        int httpStatus);
}
