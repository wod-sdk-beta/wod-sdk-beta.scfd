using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Marketplace;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.Meta;

namespace ScfdSources.Tests.E2E;

public sealed class MarketplaceSetupVerbTests
{
    [Fact]
    public async Task Setup_ShouldProvisionTheProfileAndPrintItsIdsLast()
    {
        await using var host = await StartAsync();

        var first = await Run(host.Services, ["setup", "--profile", "haven", "--run"]);
        var again = await Run(host.Services, ["setup", "--profile", "haven"]);

        first.Exit.Should().Be(0, first.Error);
        var result = Last(first.Output);
        result.GetProperty("profile").GetString().Should().Be("haven");
        var searches = result.GetProperty("searches").EnumerateArray().ToArray();
        searches.Select(item => item.GetProperty("key").GetString()).Should().Equal("apartments-rent", "houses-rent", "daily-rent",
            "joymee-apartments-rent", "birbir-apartments-rent", "birbir-collection", "domtut-apartments-rent");
        searches.Select(item => item.GetProperty("subscriptionId").GetGuid()).Should().OnlyHaveUniqueItems();
        result.GetProperty("runs").GetArrayLength().Should().Be(5, "--run queues only active collection");
        result.GetProperty("consumerKey").ValueKind.Should().Be(JsonValueKind.Null, "setup issues no key unless asked");
        again.Exit.Should().Be(0, again.Error);
        var repeated = Last(again.Output);
        foreach (string id in new[] { "tenantId" })
            repeated.GetProperty(id).GetGuid().Should().Be(result.GetProperty(id).GetGuid());
        searches.Take(3).Select(item => item.GetProperty("contentSourceId").GetGuid()).Distinct().Should().ContainSingle("OLX searches share one source");
        searches.Select(item => item.GetProperty("contentSourceId").GetGuid()).Distinct().Should().HaveCount(5);
        repeated.GetProperty("searches").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetGuid())
            .Should().Equal(searches.Select(item => item.GetProperty("subscriptionId").GetGuid()));
        repeated.GetProperty("runs").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Setup_ShouldIssueTheConsumerKeyOnceAndKeepItsSecretOffStderr()
    {
        await using var host = await StartAsync();

        var issued = await Run(host.Services, ["setup", "--profile", "haven", "--issue-key"]);
        var reissued = await Run(host.Services, ["setup", "--profile", "haven", "--issue-key"]);
        var rotated = await Run(host.Services, ["setup", "--profile", "haven", "--rotate-key"]);
        var status = await Run(host.Services, ["status", "--profile", "haven"]);

        issued.Exit.Should().Be(0, issued.Error);
        var key = Last(issued.Output).GetProperty("consumerKey");
        string secret = key.GetProperty("secret").GetString()!;
        secret.Should().StartWith(key.GetProperty("prefix").GetString());
        issued.Error.Should().NotContain(secret);
        var kept = Last(reissued.Output).GetProperty("consumerKey");
        kept.GetProperty("id").GetGuid().Should().Be(key.GetProperty("id").GetGuid());
        kept.GetProperty("secret").ValueKind.Should().Be(JsonValueKind.Null, "a secret is readable only once");
        var replaced = Last(rotated.Output).GetProperty("consumerKey");
        replaced.GetProperty("id").GetGuid().Should().NotBe(key.GetProperty("id").GetGuid());
        replaced.GetProperty("secret").GetString().Should().NotBeNullOrEmpty().And.NotBe(secret);
        Last(status.Output).GetProperty("activeKeys").GetInt32().Should().Be(1, "rotation revokes the old key");
    }

    [Fact]
    public async Task Setup_ShouldLeaveOneKeyAndOneSubscriptionPerSearch_WhenSeveralCallersRotateAtOnce()
    {
        await using var host = await StartAsync();
        using var together = new Barrier(4);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            together.SignalAndWait(TimeSpan.FromSeconds(30)).Should().BeTrue();
            return await Run(host.Services, ["setup", "--profile", "haven", "--rotate-key"]);
        })));
        var status = await Run(host.Services, ["status", "--profile", "haven"]);
        var kept = await Run(host.Services, ["setup", "--profile", "haven", "--issue-key"]);

        answers.Should().OnlyContain(answer => answer.Exit == 0);
        JsonElement[] setups = [.. answers.Select(answer => Last(answer.Output))];
        setups.Select(setup => string.Join(',', setup.GetProperty("searches").EnumerateArray().Select(search => search.GetProperty("subscriptionId").GetGuid())))
            .Distinct().Should().ContainSingle("equal calls find or make the same subscriptions");
        Guid[] keys = [.. setups.Select(setup => setup.GetProperty("consumerKey").GetProperty("id").GetGuid())];
        keys.Should().OnlyHaveUniqueItems("every caller gets a secret of its own");
        Last(status.Output).GetProperty("activeKeys").GetInt32().Should().Be(1, "each rotation revokes the key of the one before it");
        keys.Should().Contain(Last(kept.Output).GetProperty("consumerKey").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Status_ShouldReadEachSearchCadenceInOneShortLineAndWriteNothing()
    {
        await using var host = await StartAsync();

        var missing = await Run(host.Services, ["status", "--profile", "haven"]);
        await Run(host.Services, ["setup", "--profile", "haven", "--schedules"]);
        var status = await Run(host.Services, ["status", "--profile", "haven"]);
        var again = await Run(host.Services, ["status", "--profile", "haven"]);

        missing.Exit.Should().Be(1);
        status.Exit.Should().Be(0, status.Error);
        string last = status.Output.TrimEnd().Split('\n')[^1];
        var lines = JsonDocument.Parse(last).RootElement.GetProperty("pipelines").EnumerateArray().Select(item => item.GetString()!).ToArray();
        lines.Should().HaveCount(7);
        lines.Take(3).Should().OnlyContain(line => line.Contains("capture 2h due ") && line.Contains("check 1d due ")
            && line.EndsWith("; events 0", StringComparison.Ordinal));
        lines[3].Should().Contain("joymee-apartments-rent capture 2h due ").And.NotContain("check");
        lines[4].Should().Be("birbir-apartments-rent imports; events 0");
        lines[5].Should().Contain("birbir-collection capture 2h due ").And.NotContain("check");
        lines[6].Should().Be("domtut-apartments-rent imports; events 0");
        again.Output.Should().Be(status.Output, "status reads and never queues or writes");
        await using var scope = host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().GetAllSubscriptionsAsync()).ValueOrThrow()
            .Should().HaveCount(7).And.OnlyContain(subscription => subscription.LastReadAtUtc == null, "the verb's look is no consumer's read");
    }

    [Fact]
    public async Task Setup_ShouldSayWhatItLeftAlone_WhenAnOperatorTurnedTheSchedulesOffAndSuspendedTheSubscription()
    {
        await using var host = await StartAsync();
        var first = Last((await Run(host.Services, ["setup", "--profile", "haven", "--schedules"])).Output).GetProperty("searches")[0];
        first.GetProperty("subscriptionStatus").GetString().Should().Be("active");
        first.GetProperty("schedulesLeftOff").GetArrayLength().Should().Be(0);
        Guid subscription = first.GetProperty("subscriptionId").GetGuid();
        using (var scope = host.Services.CreateScope())
        {
            var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
            var pipeline = (await registry.GetPipelineAsync(first.GetProperty("pipelineId").GetGuid())).ValueOrThrow();
            (await registry.UpdatePipelineAsync(pipeline.Id, new() { Name = pipeline.Name, Scope = pipeline.Scope, Schedules = [] })).ValueOrThrow();
            (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SetStateAsync(subscription, SubscriptionStatus.Suspended)).ValueOrThrow();
        }

        var again = await Run(host.Services, ["setup", "--profile", "haven", "--schedules"]);
        var status = await Run(host.Services, ["status", "--profile", "haven"]);

        again.Exit.Should().Be(0, again.Error);
        again.Error.Should().Contain(
            $"subscription {subscription} (suspended by an operator, left as it is); an operator turned capture and check off, left off");
        var left = Last(again.Output).GetProperty("searches")[0];
        (left.GetProperty("subscriptionId").GetGuid(), left.GetProperty("subscriptionStatus").GetString()).Should().Be((subscription, "suspended"));
        left.GetProperty("schedulesLeftOff").EnumerateArray().Select(item => item.GetString()).Should().Equal("capture", "check");
        status.Output.Should().Contain("subscription suspended");
    }

    [Fact]
    public async Task Setup_ShouldKeepCollectedSourcesClosed_WhenRegisteringAndRepeating()
    {
        await using var host = await StartAsync();
        var startup = (await SourcesAsync(host)).ToDictionary(source => source.Key, source => source.Id);

        var first = await Run(host.Services, ["setup", "--profile", "haven"]);
        first.Exit.Should().Be(0, first.Error);
        await AssertClosedAsync(host, Last(first.Output), startup);

        var repeated = await Run(host.Services, ["setup", "--profile", "haven", "--schedules"]);
        repeated.Exit.Should().Be(0, repeated.Error);
        await AssertClosedAsync(host, Last(repeated.Output), startup);
    }

    [Theory]
    [InlineData("marketplace")]
    [InlineData("marketplace setup")]
    [InlineData("marketplace setup --profile")]
    [InlineData("marketplace setup --profile nowhere")]
    [InlineData("marketplace setup --profile haven --issue-key --rotate-key")]
    [InlineData("marketplace status --profile haven --run")]
    public async Task Setup_ShouldAnswerItsUsageWithoutServing_WhenArgumentsAreInvalid(string commandLine)
    {
        string[] args = commandLine.Split(' ');
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await ServiceHost.RunAsync(args,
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
            verbs => verbs.AddHostVerb(MarketplaceSetupVerb.Name, (services, verb, ct) =>
                MarketplaceSetupVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct)),
            output, error, CancellationToken.None);

        exit.Should().Be(2, error.ToString());
        error.ToString().Should().Contain("Usage: marketplace setup").And.Contain("Profiles: haven");
        output.ToString().Should().BeEmpty();
    }

    private static async Task<IReadOnlyList<ContentSourceModel>> SourcesAsync(WebApplication host)
    {
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();

        return (await registry.GetAllContentSourcesAsync()).ValueOrThrow();
    }

    private static async Task AssertClosedAsync(
        WebApplication host,
        JsonElement setup,
        IReadOnlyDictionary<string, Guid> startup)
    {
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = (await registry.GetAllTenantsAsync()).ValueOrThrow().Single(item => item.Slug == "haven");
        setup.GetProperty("tenantId").GetGuid().Should().Be(tenant.Id);
        var searches = setup.GetProperty("searches").EnumerateArray()
            .ToDictionary(row => row.GetProperty("key").GetString()!, row => row.GetProperty("contentSourceId").GetGuid());
        searches.Should().BeEquivalentTo(MarketplaceProfiles.Haven.Searches.ToDictionary(search => search.Key,
            search => startup[MarketplaceProvisioner.SpecOf(search.Site).Key.Value]));

        var sources = (await registry.GetAllContentSourcesAsync()).ValueOrThrow();
        sources.ToDictionary(source => source.Key, source => source.Id).Should().BeEquivalentTo(startup);
        var ids = searches.Values.ToHashSet();
        sources.Where(source => !ids.Contains(source.Id)).Select(source => source.Key)
            .Should().Equal(AfishaContentPackage.SourceKey);
        var haven = sources.Where(source => ids.Contains(source.Id)).ToArray();
        haven.Where(source => source.Url.AbsolutePath != "/import").Select(source => source.Key)
            .Should().BeEquivalentTo(new[] { OlxConstants.SourceKey, "joymee_uz_website", "birbir_uz_collection" });
        haven.Where(source => source.Url.AbsolutePath == "/import").Select(source => source.Key)
            .Should().BeEquivalentTo(new[] { "birbir_uz_website", "domtut_uz_website" });
        haven.Should().OnlyContain(source => source.ModelProcessingModeType == ModelProcessingModeType.Off);
    }

    private static JsonElement Last(string output) => JsonDocument.Parse(output.TrimEnd().Split('\n')[^1]).RootElement.Clone();

    private static async Task<WebApplication> StartAsync()
    {
        var database = await ContentSourcePostgres.NewDatabaseAsync();
        var builder = TestHostBuilder.Compose(new() { ["DatabaseSettings:ConnectionString"] = database });
        builder.Services.AddEveryRegisteredSourceWithoutPackages(builder.Configuration).AddSourcePackages(EverySource.MarketplaceSpecsOf(MarketplaceProfiles.Haven));
        var host = builder.BuildOwning(database);
        await host.ConfigureAsync();

        return host;
    }

    private static Task<(int Exit, string Output, string Error)> Run(IServiceProvider services, string[] arguments) =>
        VerbOutput.CaptureAsync((output, error) => MarketplaceSetupVerb.RunAsync(services, arguments, output, error, CancellationToken.None));
}
