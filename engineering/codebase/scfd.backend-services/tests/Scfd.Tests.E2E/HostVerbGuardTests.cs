using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Meta;

namespace Scfd.Tests.E2E;

/// <summary>The deployed host's <see cref="ServiceVerbList"/>: unknown verbs, <c>help</c>, serving, store errors.</summary>
public sealed class HostVerbGuardTests
{
    /// <summary>Holds a database nothing listens on, so a verb that reads the store fails at once.</summary>
    private const string Unreachable = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1";

    [Theory]
    [InlineData("pipeline show")]
    [InlineData("Pipelines show")]
    [InlineData("serve")]
    [InlineData("helpme")]
    public async Task VerbGuard_ShouldExit2ListingEveryVerbWithoutAHost_WhenTheFirstWordIsUnknown(string commandLine)
    {
        string[] args = commandLine.Split(' ');

        var run = await Run(args);

        run.Exit.Should().Be(2, run.Error);
        run.IsBuilt.Should().BeFalse("no host is built, so nothing serves, no worker starts and the database is never opened");
        run.Error.Should().Contain($"unknown verb '{args[0]}'");
        foreach (string verb in Program.Verbs.Names)
            run.Error.Should().Contain(verb);
        run.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task Help_ShouldListEveryVerbAndExit0WithoutAHost(string word)
    {
        var run = await Run([word]);

        run.Exit.Should().Be(0, run.Error);
        run.IsBuilt.Should().BeFalse();
        run.Output.Should().Contain("Usage: dotnet Scfd.Api.dll");
        foreach (string verb in Program.Verbs.Names)
            run.Output.Should().Contain(verb);
        Program.Verbs.Names.Should().Contain(["ocharo", "marketplace", "rental-terms", "post-tags", "extract", "subjects", "processing",
            "sources", "pipelines", "subscriptions", "assets", "migrate", "config", "help"]);
        run.Error.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("--environment=Development")]
    [InlineData("--urls=http://127.0.0.1:0")]
    public async Task VerbGuard_ShouldServe_WhenThereIsNoArgumentOrAHostSettingComesFirst(string commandLine)
    {
        string[] args = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Func<Task> boot = () => Run(args);

        await boot.Should().ThrowAsync<ServedException>("the guard hands a host setting, or no argument, to the serving boot");
    }

    [Fact]
    public async Task VerbGuard_ShouldExit2BeforeBuildingTheHost_WhenAConfigurationOverrideIsBare()
    {
        var run = await Run(["urls=http://127.0.0.1:0"]);

        run.Exit.Should().Be(2);
        run.IsBuilt.Should().BeFalse();
        run.Error.Should().Contain("--Key=value");
        run.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData("pipelines show --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("pipelines active")]
    [InlineData("sources catalog")]
    [InlineData("ocharo status")]
    [InlineData("marketplace status --profile haven")]
    public async Task HostVerb_ShouldExit1WithOneLineAndNoStackTrace_WhenTheStoreFails(string commandLine)
    {
        string[] args = commandLine.Split(' ');

        var run = await Run(args);

        run.Exit.Should().Be(1, run.Error);
        run.IsBuilt.Should().BeTrue();
        run.Error.Should().StartWith(args[0]).And.NotContain("   at ", "a store error is one line, not a stack trace");
        run.Output.Should().BeEmpty();
    }

    private static async Task<(int Exit, string Output, string Error, bool IsBuilt)> Run(string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        bool isBuilt = false;
        int exit = await Program.Verbs.RunAsync(args,
            builder =>
            {
                isBuilt = true;
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DB_CONNECTION"] = Unreachable,
                    ["DatabaseSettings:ConnectionString"] = Unreachable,
                    ["Scfd:Worker:Enabled"] = "false",
                    ["Logging:LogLevel:Default"] = "Warning",
                });
                builder.Configure();
                builder.Services.AddFakeFiles();
            },
            _ => throw new ServedException(),
            output, error, CancellationToken.None);

        return (exit, output.ToString(), error.ToString(), isBuilt);
    }

    /// <summary>Thrown where a serving boot configures the HTTP host, so a test sees the boot, no listener.</summary>
    private sealed class ServedException() : Exception("The host went on to serve.");
}
