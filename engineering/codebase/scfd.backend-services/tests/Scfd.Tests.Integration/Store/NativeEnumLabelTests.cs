using AwesomeAssertions;
using Npgsql;
using Npgsql.NameTranslation;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Store;

/// <summary>The module's data source sends each native enum member as the label the schema already holds.</summary>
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
