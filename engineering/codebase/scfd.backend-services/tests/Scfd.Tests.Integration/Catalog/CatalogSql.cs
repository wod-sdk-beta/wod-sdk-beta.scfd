using WoD.Sdk.Beta.Be.Platforms.Enums;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.Catalog;

/// <summary>Writes catalog state straight into the tables, so a gate is tested apart from the broker.</summary>
internal static class CatalogSql
{
    internal const string Key = "test.entry";

    internal static async Task ExecuteAsync(
        string connectionString,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Links a source to the entry and records the entry as off.</summary>
    internal static async Task TurnOffAsync(
        string connectionString,
        Guid contentSourceId,
        string key = Key)
    {
        await ExecuteAsync(connectionString, "UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@id", ("key", key), ("id", contentSourceId));
        await SetAsync(connectionString, key, false);
    }

    /// <summary>Writes the entry's record.</summary>
    internal static Task SetAsync(
        string connectionString,
        string key,
        bool isTurnedOn)
    {
        return ExecuteAsync(connectionString, """
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES(@key,@on,'test')
            ON CONFLICT(key) DO UPDATE SET is_turned_on=@on
            """, ("key", key), ("on", isTurnedOn));
    }
}

/// <summary>A catalog a test controls: its entries, the sources it finds and what its set-up does.</summary>
internal sealed class TestCatalog(string key, params CatalogEntry[] entries) : IContentSourceCatalog
{
    internal List<string> SetUps { get; } = [];

    internal Func<string, Result<CatalogSetUp>> SetUp { get; set; } = _ => Result<CatalogSetUp>.Ok(new CatalogSetUp([]));

    internal IReadOnlyList<CatalogContentSourceLink> Links { get; set; } = [];

    public string Key { get; } = key;

    public IReadOnlyList<CatalogEntry> Entries()
    {
        return entries;
    }

    public Task<Result<CatalogSetUp>> SetUpAsync(string entryKey, CancellationToken cancellationToken = default)
    {
        SetUps.Add(entryKey);
        return Task.FromResult(SetUp(entryKey));
    }

    public Task<IReadOnlyList<CatalogContentSourceLink>> FindContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Links);
    }

    internal static CatalogEntry Entry(string key, string name = "Entry")
    {
        return new()
        {
            Key = key, Catalog = key.Split('.')[0], Name = name, Type = CatalogType.Events, Channels = 1,
            Hosts = [new CatalogHost(PlatformInstanceType.Other, new Uri("https://mstar.uz/"))],
        };
    }
}
