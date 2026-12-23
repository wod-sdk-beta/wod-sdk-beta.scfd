using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Ocharo;
using Scfd.Api.Sources;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Meta;

namespace ScfdSources.Tests.E2E;

public sealed partial class ContentSourcesVerbTests
{
    private const string AfishaPublisher = "Afisha Uzbekistan";

    [Fact]
    public async Task List_prints_each_sources_id_family_handle_and_mode_and_writes_nothing()
    {
        await using var host = await StartAsync();
        await Ocharo(host.Services, "setup");
        var sources = await OcharoContentSources(host.Services);

        var list = await Run(host.Services, "processing", "--list");
        var again = await Run(host.Services, "processing", "--list");

        list.Exit.Should().Be(0, list.Error);
        var lines = Lines(list.Output);
        lines.Should().HaveCount(sources.Count).And.OnlyContain(line => ListLine().IsMatch(line));
        lines.Should().OnlyContain(line => line.EndsWith(" off"), "Ocharo setup registers sources closed to models");
        var afishaKey = sources.Single(source => source.Url.IdnHost == "www.afisha.uz").Key;
        lines.Should().Contain(line => line.Contains($" {afishaKey} "));
        lines.Select(line => Guid.Parse(line.Split(' ')[0])).Should().BeEquivalentTo(sources.Select(source => source.Id));
        again.Output.Should().Be(list.Output, "listing reads and never writes");
    }

    [Fact]
    public async Task Listing_a_publisher_by_name_prints_each_declared_mode_and_leaves_the_others_out()
    {
        await using var host = await StartAsync();
        await Ocharo(host.Services, "setup");
        await Declare(host.Services, "afisha", ModelProcessingModeType.Auto);
        var afisha = (await OcharoContentSources(host.Services)).Single(source => source.Url.IdnHost == "www.afisha.uz");

        var run = await Run(host.Services, "processing", "--list", "--publisher", AfishaPublisher.ToUpperInvariant());

        run.Exit.Should().Be(0, run.Error);
        Lines(run.Output).Should().Equal($"{afisha.Id:D} {afisha.Key} auto");
        var modes = (await OcharoContentSources(host.Services)).ToDictionary(source => source.Id, source => source.ModelProcessingModeType);

        modes[afisha.Id].Should().Be(ModelProcessingModeType.Auto);
        modes.Where(item => item.Key != afisha.Id).Should().OnlyContain(item => item.Value == ModelProcessingModeType.Off);
    }

    [Fact]
    public async Task Listing_by_id_and_by_family_handle_names_each_source_once()
    {
        await using var host = await StartAsync();
        await Ocharo(host.Services, "setup");
        await Declare(host.Services, "afisha", ModelProcessingModeType.Manual);
        var sources = await OcharoContentSources(host.Services);
        var afisha = sources.Single(source => source.Url.IdnHost == "www.afisha.uz");
        var other = sources.First(source => source.Id != afisha.Id);

        var run = await Run(host.Services, "processing", "--list", "--source", afisha.Key!.ToUpperInvariant(), "--source", other.Id.ToString("D"),
            "--publisher", AfishaPublisher);

        run.Exit.Should().Be(0, run.Error);
        Lines(run.Output).Should().BeEquivalentTo($"{afisha.Id:D} {afisha.Key} manual", $"{other.Id:D} {other.Key ?? other.Id.ToString("D")} off");
    }

    [Theory]
    [InlineData("--source", "nothing/here")]
    [InlineData("--publisher", "No such publisher")]
    public async Task A_selector_that_matches_nothing_refuses_the_whole_list(string option, string value)
    {
        await using var host = await StartAsync();
        await Ocharo(host.Services, "setup");

        var run = await Run(host.Services, "processing", "--list", "--source", "page/www.afisha.uz", option, value);

        run.Exit.Should().Be(1);
        run.Error.Should().Contain("sources processing:");
        run.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task The_verb_answers_its_usage_through_the_service_host_without_serving()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await ServiceHost.RunAsync(["sources", "processing"],
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1",
                });
                builder.Configure();
                builder.Services.AddFakeFiles();
                builder.Services.AddEveryRegisteredSource(builder.Configuration);
            },
            _ => throw new InvalidOperationException("A verb must not start the source host."),
            verbs => verbs.AddHostVerb(ContentSourcesVerb.Name, (services, verb, ct) =>
                ContentSourcesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct)),
            output, error, CancellationToken.None);

        exit.Should().Be(2, error.ToString());
        error.ToString().Should().Contain("Usage: sources processing");
        output.ToString().Should().BeEmpty();
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static async Task<List<ContentSourceModel>> OcharoContentSources(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = Assert.IsType<Result<IReadOnlyList<TenantModel>>.Success>(
            await registry.ListTenantsAsync()).Value.Single(item => item.Slug == "ocharo");
        var sources = new List<ContentSourceModel>();
                    sources.AddRange(Assert.IsType<Result<IReadOnlyList<ContentSourceModel>>.Success>(await registry.ListContentSourcesAsync()).Value);

        return sources;
    }

    private static async Task Declare(IServiceProvider services, string publisherId, ModelProcessingModeType mode)
    {
        await using var scope = services.CreateAsyncScope();
        var setup = await scope.ServiceProvider.GetRequiredService<OcharoContentSourceProvisioner>()
            .EnsureAsync(contentPublisherIds: [publisherId], modelProcessing: mode);

        Assert.IsType<Result<OcharoSetup>.Success>(setup);
    }

    private static async Task Ocharo(IServiceProvider services, params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await OcharoSetupVerb.RunAsync(services, arguments, output, error, CancellationToken.None);

        exit.Should().Be(0, error.ToString());
    }

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        var database = await ContentSourcePostgres.NewDatabaseAsync();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DatabaseSettings:ConnectionString"] = database,
            ["Scfd:Operator:ApiKey"] = "hv_SourcesVerbTestOperator000000000",
            ["Scfd:Worker:Enabled"] = "false",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
        });
        builder.WebHost.UseTestServer();
        builder.Configure();
        builder.Services.AddFakeFiles();
        builder.Services.AddEveryRegisteredSourceWithoutPackages(builder.Configuration).AddSourcePackages(EverySource.OcharoDefaultSpecs);
        var host = builder.BuildOwning(database);
        await host.ConfigureAsync();

        return host;
    }

    private static async Task<(int Exit, string Output, string Error)> Run(IServiceProvider services, params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await ContentSourcesVerb.RunAsync(services, arguments, output, error, CancellationToken.None);

        return (exit, output.ToString(), error.ToString());
    }

    [GeneratedRegex(@"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12} \S+ (off|manual|auto)$")]
    private static partial Regex ListLine();
}
