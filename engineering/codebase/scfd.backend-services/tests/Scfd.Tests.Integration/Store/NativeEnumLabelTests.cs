using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Npgsql.NameTranslation;
using Scfd.Tests.Integration.Repositories;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Store;

/// <summary>Each enum member is written as a label the schema holds, and the schema holds no other.</summary>
public sealed class NativeEnumLabelTests
{
    [Fact]
    public async Task DataSource_ShouldSendTheSchemasLabel_ForEveryMember()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("native_labels");
        await using var store = ScfdEnumMappings.CreateDataSource(database);

        await AssertLabelsAsync<PlatformInstanceType>(store, "platform_instance_type");
        await AssertLabelsAsync<ContentSourceReadMethod>(store, "content_source_read_method");
        await AssertLabelsAsync<RobotsPolicyType>(store, "robots_policy_type");
        await AssertLabelsAsync<ContentSourceStatus>(store, "content_source_status");
    }

    [Fact]
    public async Task Schema_ShouldHoldExactlyTheWrittenLabels_ForEveryEnumColumnOfTheContentTables()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var model = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Model;
        await using var store = ScfdEnumMappings.CreateDataSource(host.ConnectionString);
        Type[] rows =
        [
            typeof(ContentPublisherEntity), typeof(ContentSourceEntity), typeof(ContentSourceCategoryEntity),
            typeof(ContentSourceSettingsEntity),
        ];
        List<string> checkedColumns = [];

        foreach (var entity in rows.Select(row => model.FindEntityType(row)!))
            foreach (var property in entity.GetDeclaredProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (!type.IsEnum)
                    continue;

                var (table, column) = (entity.GetTableName()!, property.GetColumnName());
                checkedColumns.Add($"{table}.{column}");
                List<string> written = [];
                foreach (var member in Enum.GetValues(type))
                    written.Add(property.GetValueConverter() is { } converter
                        ? (string)converter.ConvertToProvider(member)!
                        : await SentLabelAsync(store, member));

                (await StoredLabelsAsync(store, table, column)).Should().BeEquivalentTo(written,
                    $"{table}.{column} must hold each member and no label the module cannot read");
            }

        checkedColumns.Should().BeEquivalentTo(
            "content_sources.platform_instance_type", "content_sources.read_method",
            "content_source_settings.model_processing_mode_type", "content_source_settings.robots_policy_type",
            "content_source_settings.status");
    }

    private static async Task<string> SentLabelAsync(NpgsqlDataSource store, object member)
    {
        await using var send = store.CreateCommand("SELECT @value::text");
        send.Parameters.AddWithValue("value", member);

        return (string)(await send.ExecuteScalarAsync())!;
    }

    // A native enum column takes its type's labels; a text column takes the values its CHECK lists.
    private static async Task<IReadOnlyList<string>> StoredLabelsAsync(
        NpgsqlDataSource store,
        string table,
        string column)
    {
        await using var query = store.CreateCommand($"""
            SELECT e.enumlabel::text FROM pg_attribute a
            JOIN pg_enum e ON e.enumtypid = a.atttypid
            WHERE a.attrelid = 'scfd.{table}'::regclass AND a.attname = '{column}'
            UNION ALL
            SELECT (regexp_matches(pg_get_constraintdef(c.oid), $label$'([^']*)'::text$label$, 'g'))[1] FROM pg_attribute a
            JOIN pg_constraint c ON c.conrelid = a.attrelid AND c.contype = 'c' AND c.conkey = ARRAY[a.attnum]
            WHERE a.attrelid = 'scfd.{table}'::regclass AND a.attname = '{column}'
            """);
        List<string> labels = [];
        await using var reader = await query.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            labels.Add(reader.GetString(0));

        return labels;
    }

    private static async Task AssertLabelsAsync<TEnum>(NpgsqlDataSource store, string type) where TEnum : struct, Enum
    {
        // The rule that named these labels before the store took one mapper for every column.
        var former = new NpgsqlSnakeCaseNameTranslator();
        await using var labels = store.CreateCommand($"SELECT unnest(enum_range(NULL::scfd.{type}))::text");
        var stored = new List<string>();
        await using (var reader = await labels.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                stored.Add(reader.GetString(0));

        foreach (var value in Enum.GetValues<TEnum>())
        {
            await using var send = store.CreateCommand("SELECT @value::text");
            send.Parameters.AddWithValue("value", value);
            var label = (string)(await send.ExecuteScalarAsync())!;

            label.Should().Be(former.TranslateMemberName(value.ToString())).And.BeOneOf(stored);
        }
    }
}
