using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Scfd.Api.Configurations;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;

namespace ScfdSources.Tests.E2E;

/// <summary>Starts the deployed internal host again and again over one database that its first start created.</summary>
public sealed class FreshDatabaseRestartTests
{
    private static readonly string[] SyncedTables =
        ["content_publishers", "content_sources", "content_source_categories", "content_source_settings", "pipelines", "schedules"];

    [Fact]
    public async Task Restart_ShouldWriteOnlyADriftedRowAndUploadNoLogoAgain_WhenOlxAndAfishaStartOnTheirOwnDatabase()
    {
        var database = (await PostgresServer.SharedAsync()).NewDatabase("sources_restart");
        var files = new InMemoryFiles(new FakeFilesOptions(), TimeProvider.System);
        var uploads = new CountedUploads(files.Uploads);

        await using var first = await StartAsync(database, files, uploads);
        var created = await StoreSnapshot.TakeAsync(first);
        int logos = uploads.Count;

        foreach (string table in SyncedTables)
            Assert.NotEmpty(created.Rows(table));
        Assert.Equal(OlxContentPackage.Declaration.ContentSources.Count + AfishaContentPackage.Declaration.ContentSources.Count,
            created.Rows("content_sources").Count);
        Assert.True(logos > 0, "the first start uploads the publishers' logos");

        await using var second = await StartAsync(database, files, uploads);

        Assert.Empty((await StoreSnapshot.TakeAsync(second)).ChangedSince(created));
        Assert.Equal(logos, uploads.Count);

        // One stored name drifts from its declaration, so the next start has exactly one row to write.
        var publisher = created.Rows("content_publishers")[0];
        await ExecuteAsync(database, "UPDATE scfd.content_publishers SET name = 'Drifted' WHERE id = @id", Guid.Parse(publisher.Text("id")));
        var drifted = await StoreSnapshot.TakeAsync(second);

        await using var third = await StartAsync(database, files, uploads);
        var repaired = await StoreSnapshot.TakeAsync(third);

        Assert.Equal(["content_publishers"], repaired.ChangedSince(drifted));
        var before = drifted.Rows("content_publishers").Select(row => row.Signature).ToHashSet();
        var written = Assert.Single(repaired.Rows("content_publishers"), row => !before.Contains(row.Signature));
        Assert.Equal(publisher.Text("id"), written.Text("id"));
        Assert.Equal(publisher.Text("created_at"), written.Text("created_at"));
        Assert.Equal(publisher.Text("name"), written.Text("name"));
        Assert.NotEqual(publisher.Text("updated_at"), written.Text("updated_at"));
        Assert.Equal(["updated_at"], written.ChangedColumns(publisher));
        Assert.Equal(logos, uploads.Count);
    }

    private static async Task<WebApplication> StartAsync(string database, InMemoryFiles files, IFileUploadsBroker uploads)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DatabaseSettings:ConnectionString"] = database,
            ["Scfd:Operator:ApiKey"] = "hv_" + new string('r', 32),
            ["Scfd:Worker:Enabled"] = "false",
            ["Scfd:Sources:Audience"] = "internal",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
        });
        builder.WebHost.UseTestServer();
        builder.Configure();
        builder.Services.AddFakeFiles();
        builder.Services.Replace(ServiceDescriptor.Singleton<IFileStoreBroker>(files.Store));
        builder.Services.Replace(ServiceDescriptor.Singleton(uploads));
        var host = builder.Build();
        await host.ConfigureAsync();

        return host;
    }

    private static async Task ExecuteAsync(string database, string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private sealed class CountedUploads(IFileUploadsBroker inner) : IFileUploadsBroker
    {
        private int count;

        /// <summary>Gets how many uploads the hosts attempted.</summary>
        internal int Count => Volatile.Read(ref count);

        /// <inheritdoc />
        public Task<Result<FileModel>> UploadAsync(Stream content, UploadSpec spec, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref count);

            return inner.UploadAsync(content, spec, cancellationToken);
        }
    }
}
