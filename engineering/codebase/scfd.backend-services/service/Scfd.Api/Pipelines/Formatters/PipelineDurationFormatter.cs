using System.Globalization;
using System.Text;

namespace Scfd.Api.Pipelines.Formatters;

/// <summary>Formats a duration as the <c>pipelines</c> verb spells it: <c>15m</c> or <c>2h30m</c>.</summary>
internal static class PipelineDurationFormatter
{
    /// <summary>Spells a whole, positive duration in units; any other in <c>TimeSpan</c> form.</summary>
    internal static string Format(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero || duration.Ticks % TimeSpan.TicksPerSecond != 0)
            return duration.ToString("c", CultureInfo.InvariantCulture);

        long seconds = (long)duration.TotalSeconds;
        var text = new StringBuilder();
        if (seconds / 3600 > 0)
            text.Append(CultureInfo.InvariantCulture, $"{seconds / 3600}h");
        if (seconds % 3600 / 60 > 0)
            text.Append(CultureInfo.InvariantCulture, $"{seconds % 3600 / 60}m");
        if (seconds % 60 > 0)
            text.Append(CultureInfo.InvariantCulture, $"{seconds % 60}s");

        return text.ToString();
    }
}
