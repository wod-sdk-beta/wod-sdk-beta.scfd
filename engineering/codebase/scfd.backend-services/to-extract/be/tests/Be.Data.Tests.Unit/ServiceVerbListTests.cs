using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Meta;

namespace Be.Data.Tests.Unit;

/// <summary>Checks <c>help</c>, the refusal of an unknown verb and how a listed verb runs.</summary>
public sealed class ServiceVerbListTests
{
    private static readonly ServiceVerbList Verbs = new ServiceVerbList("dotnet Orders.Api.dll", "serves the orders API")
        .AddPreHost("keys", static async (verb, _) =>
        {
            await verb.Output.WriteAsync(string.Join(' ', verb.Arguments));
            return 0;
        })
        .Add("reindex", static (_, _, _) => throw new TimeoutException("planted-text"));

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("--help reindex")]
    public async Task Help_ShouldListEveryVerbAndBuildNoHost(string commandLine)
    {
        var run = await RunAsync(commandLine);

        run.Should().Be((0, """
            Usage: dotnet Orders.Api.dll [<verb> [arguments]]
            Verbs: keys, reindex, migrate, config, help
            With no verb the host serves the orders API; a verb with wrong arguments prints its own usage and exits 2.

            """.ReplaceLineEndings("\n"), "", false));
    }

    [Fact]
    public async Task UnknownVerb_ShouldExitTwoAndNameEveryVerb_WithNoHostBuilt()
    {
        var run = await RunAsync("reindx");

        (run.Exit, run.Output, run.IsBuilt).Should().Be((2, "", false));
        run.Error.Should().Contain("unknown verb 'reindx'").And.ContainAll(Verbs.Names);
    }

    [Fact]
    public async Task PreHostVerb_ShouldRunWithItsArgumentsBeforeAnyHostIsBuilt()
    {
        (await RunAsync("keys generate --role signing")).Should().Be((0, "generate --role signing", "", false));
    }

    [Fact]
    public async Task HostVerb_ShouldExitOneWithOneLine_WhenTheStoreFails()
    {
        var run = await RunAsync("reindex");

        run.Should().Be((1, "", "reindex: the store failed (TimeoutException); check the database connection and run `migrate check`."
            + Environment.NewLine, true));
    }

    private static async Task<(int Exit, string Output, string Error, bool IsBuilt)> RunAsync(string commandLine)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        bool isBuilt = false;

        int exit = await Verbs.RunAsync(commandLine.Split(' '), _ => isBuilt = true,
            _ => throw new InvalidOperationException("No verb serves."), output, error, CancellationToken.None);

        return (exit, output.ToString(), error.ToString(), isBuilt);
    }
}
