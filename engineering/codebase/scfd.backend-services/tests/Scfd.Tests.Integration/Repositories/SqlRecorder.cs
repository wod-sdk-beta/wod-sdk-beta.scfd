using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Npgsql.NameTranslation;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>Records every statement a host sends with the values it binds.</summary>
internal sealed class SqlRecorder : IDisposable
{
    private readonly ConcurrentQueue<(string Sql, object?[] Values)> _statements = new();

    private readonly ActivityListener _listener = new()
    {
        ShouldListenTo = static source => source.Name == "Npgsql",
        // Npgsql hands a command to the enrichment callbacks only inside a sampled activity.
        Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
    };

    internal SqlRecorder()
    {
        ActivitySource.AddActivityListener(_listener);
    }

    /// <summary>Gets the statements since the last reset, with array values flattened.</summary>
    internal IReadOnlyList<(string Sql, object?[] Values)> Statements => [.. _statements];

    /// <summary>Forgets the statements recorded so far.</summary>
    internal void Reset()
    {
        _statements.Clear();
    }

    /// <summary>Replaces the module's data source with a recorded one over the same database and enum types.</summary>
    internal void Register(IServiceCollection services)
    {
        services.AddKeyedSingleton(ScfdModuleConstants.ServiceKey, (provider, _) =>
        {
            var labels = new NpgsqlSnakeCaseNameTranslator();
            var builder = new NpgsqlDataSourceBuilder(
                provider.GetRequiredService<IOptions<ScfdModuleOptions>>().Value.ConnectionString);
            builder.MapEnum<PlatformInstanceType>("scfd.platform_instance_type", labels);
            builder.MapEnum<ContentSourceReadMethod>("scfd.content_source_read_method", labels);
            builder.MapEnum<RobotsPolicyType>("scfd.robots_policy_type", labels);
            builder.MapEnum<ContentSourceStatus>("scfd.content_source_status", labels);
            builder.ConfigureTracing(tracing => tracing
                .ConfigureCommandEnrichmentCallback((_, command) => Record(command.CommandText, command.Parameters))
                .ConfigureBatchEnrichmentCallback((_, batch) =>
                {
                    foreach (NpgsqlBatchCommand command in batch.BatchCommands)
                        Record(command.CommandText, command.Parameters);
                }));
            return builder.Build();
        });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _listener.Dispose();
    }

    private void Record(string sql, NpgsqlParameterCollection parameters)
    {
        _statements.Enqueue((sql, [.. parameters.Select(parameter => parameter.Value)
            .SelectMany(value => value is Array column ? column.Cast<object?>() : [value])]));
    }
}
