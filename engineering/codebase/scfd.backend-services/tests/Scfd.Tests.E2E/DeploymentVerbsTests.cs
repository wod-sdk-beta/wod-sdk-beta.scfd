using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using WoD.Sdk.Beta.Be.Meta;
using AwesomeAssertions;
using Npgsql;

namespace Scfd.Tests.E2E;

public sealed class DeploymentVerbsTests
{
    [Fact]
    public async Task MigrateSets_ShouldListEveryMigrationSet_WhenTargetSettingsAreAbsent()
    {
        var run = await Run(["migrate", "sets", "--json"], new Dictionary<string, string?>());

        run.Exit.Should().Be(0, run.Error);
        run.Output.Should().Contain("\"scfd\"").And.Contain("migrate-result ").And.NotContain("\"distributed_cache\"");
    }

    [Fact]
    public async Task ConfigCheck_ShouldExit1WithoutEchoingSecrets_WhenAValueOrAWorkerKeyIsUnknown()
    {
        const string secret = "synthetic-secret-must-not-be-printed";
        var run = await Run(["config", "check"], new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = "",
            ["DatabaseSettings:ConnectionString"] = "",
            ["Scfd:Operator:ApiKey"] = secret,
            ["Scfd:Worker:Enabeld"] = "false",
        });

        run.Exit.Should().Be(1, run.Error);
        run.Output.Should().Contain("config-result ").And.Contain("Scfd:Worker:Enabeld").And.NotContain(secret);
    }

    [Fact]
    public async Task ConfigCheck_ShouldExit0_WhenTheDatabaseIsUnreachable()
    {
        var run = await Run(["config", "check"], new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1",
            ["Scfd:Worker:Enabled"] = "false",
        });

        run.Exit.Should().Be(0, run.Error);
        run.Output.Should().Contain("config-result ");
    }

    [Fact]
    public async Task Migrate_ShouldApplyTheScfdSetAndPassTheCheck_WhenTheDatabaseIsEmpty()
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("verbs", "UTF8");
        var settings = new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = database,
            ["Scfd:Worker:Enabled"] = "false",
        };
        var applied = await Run(["migrate"], settings);

        applied.Exit.Should().Be(0, applied.Error);
        applied.Output.Should().Contain("migrate-result ").And.Contain("scfd");

        var checkedRun = await Run(["migrate", "check", "--json"], settings);

        checkedRun.Exit.Should().Be(0, checkedRun.Error);
        checkedRun.Output.Should().Contain("migrate-result ");

        var rerun = await Run(["migrate"], settings);

        rerun.Exit.Should().Be(0, rerun.Error);
    }

    [Fact]
    public async Task DeployedBoot_ShouldFailWithoutCreatingTables_WhenTheDatabaseIsNotMigrated()
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("unmigrated", "UTF8");
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = database,
            ["DEPLOY_ENVIRONMENT"] = "dev",
            ["Scfd:Worker:Enabled"] = "false",
        });
        builder.Configure();
        builder.Services.AddFakeFiles();
        await using var app = builder.Build();
        Func<Task> boot = () => app.ConfigureAsync();
        await boot.Should().ThrowAsync<InvalidOperationException>();
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM information_schema.tables WHERE table_schema NOT IN ('pg_catalog', 'information_schema')";
        ((long)(await command.ExecuteScalarAsync())!).Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfigCheck_ShouldExit1NamingTheSourceAudience_WhenItIsUnknownOnEitherHost(bool isRealEstate)
    {
        var run = await Run(["config", "check"], new Dictionary<string, string?> { ["Scfd:Sources:Audience"] = "pubic" },
            builder => Compose(builder, isRealEstate));

        run.Exit.Should().Be(1, run.Output + run.Error);
        run.Output.Should().Contain("config-result ").And.Contain("Scfd:Sources:Audience");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LocalBoot_ShouldFailBeforeTouchingTheDatabase_WhenTheSourceAudienceIsUnknown(bool isRealEstate)
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("audience", "UTF8");
        Func<Task> boot = async () =>
        {
            var builder = WebApplication.CreateBuilder();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DB_CONNECTION"] = database,
                ["Scfd:Sources:Audience"] = "pubic",
                ["Scfd:Worker:Enabled"] = "false",
            });
            Compose(builder, isRealEstate);
            builder.Services.AddFakeFiles();
            await using var app = builder.Build();
            if (isRealEstate)
                await app.ConfigureRealEstateSearchAsync();
            else
                await Scfd.Api.Configurations.HostConfiguration.ConfigureAsync(app);
        };

        (await boot.Should().ThrowAsync<Exception>()).WithMessage("*Scfd:Sources:Audience*");
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM information_schema.tables WHERE table_schema NOT IN ('pg_catalog', 'information_schema')";
        ((long)(await command.ExecuteScalarAsync())!).Should().Be(0);
    }

    private static void Compose(WebApplicationBuilder builder, bool isRealEstate)
    {
        if (isRealEstate)
            builder.ConfigureRealEstateSearch(typeof(Scfd.RealEstate.Api.Program).Assembly);
        else
            Scfd.Api.Configurations.HostConfiguration.Configure(builder);
    }

    private static Task<(int Exit, string Output, string Error)> Run(string[] args, Dictionary<string, string?> settings)
    {
        return Run(args, settings, builder => builder.Configure());
    }

    private static Task<(int Exit, string Output, string Error)> Run(
        string[] args,
        Dictionary<string, string?> settings,
        Action<WebApplicationBuilder> configure)
    {
        return VerbOutput.CaptureAsync((output, error) => ServiceHost.RunAsync(args,
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(settings);
                configure(builder);
                builder.Services.AddFakeFiles();
            },
            _ => throw new InvalidOperationException("A deployment verb must never configure or start the HTTP host."),
            null, output, error, CancellationToken.None));
    }
}
