using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Keeps a monthly partition of <c>scfd.captures</c> ready for this month and the next three.</summary>
/// <remarks>Described in <c>Migrations/migrations.md</c> § Schema, <c>096-capture-partition-upkeep</c>.</remarks>
internal sealed partial class CapturePartitions(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    ILogger<CapturePartitions> logger)
{
    private const int MonthsAhead = 3;

    private IReadOnlyCollection<string> reported = [];

    /// <summary>Creates the missing partitions; a month left without one is logged once.</summary>
    /// <param name="cancellationToken">Cancels the statement.</param>
    internal async Task EnsureAsync(CancellationToken cancellationToken)
    {
        var warnings = new List<string>();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        // The function names each month it leaves out in a warning, and goes on.
        connection.Notice += (_, raised) => warnings.Add(raised.Notice.MessageText);
        await using var command = new NpgsqlCommand("SELECT scfd.ensure_capture_partitions(@months)", connection);
        command.Parameters.AddWithValue("months", MonthsAhead);
        await command.ExecuteNonQueryAsync(cancellationToken);

        foreach (var warning in warnings.Except(reported))
            LogPartitionWarningRaised(warning);

        reported = warnings;
    }

    [LoggerMessage(EventId = 1306, Level = LogLevel.Warning, Message = "Capture partitions: {Reason}")]
    private partial void LogPartitionWarningRaised(string reason);
}
