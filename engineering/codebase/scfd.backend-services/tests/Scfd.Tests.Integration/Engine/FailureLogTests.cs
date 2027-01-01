using System.Collections.Concurrent;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What the host log says about a failure whose stored message points at it.</summary>
public sealed class FailureLogTests
{
    private const string Entry = "https://mstar.uz/sitemap.xml";
    private const string Secret = "text of a private post";

    [Fact]
    public async Task FailedStep_ShouldLogWhereItFailed_WithoutTheText()
    {
        var logs = new ErrorLog();
        await using var host = await StartAsync(logs);
        host.Fetcher.Set(Entry, (_, _) => throw new InvalidOperationException(Secret, new FormatException(Secret)));

        await host.DrainAsync();

        logs.Text.Should().Contain("SCFD step enumerate failed").And.Contain(nameof(InvalidOperationException)).And.Contain(nameof(FormatException))
            .And.Contain($"at {typeof(FailureLogTests).FullName}").And.NotContain(Secret);
    }

    [Theory]
    [InlineData("schedules", "scheduler tick failed")]
    [InlineData("pipelines", "claim tick failed")]
    [InlineData("step_attempts", "queue tick failed")]
    public async Task FailedTick_ShouldLogWhereItFailed(string table, string line)
    {
        var logs = new ErrorLog();
        await using var host = await StartAsync(logs);
        host.Fetcher.Set(Entry, async (_, _) =>
        {
            // The claim is made by now; its completion needs the table.
            if (table == "step_attempts")
                await host.ExecuteAsync("ALTER TABLE scfd.step_attempts RENAME TO step_attempts_gone");

            return host.Fetcher.Response(Entry, "<urlset></urlset>", "application/xml");
        });
        if (table != "step_attempts")
            await host.ExecuteAsync($"ALTER TABLE scfd.{table} RENAME TO {table}_gone");
        using var worker = new ScfdWorker(host.Services.GetRequiredService<IServiceScopeFactory>(), Options.Create(new ScfdEngineOptions()),
            new UtcClock(host.Clock), host.Clock, host.Services.GetRequiredService<ILogger<ScfdWorker>>());

        await worker.StartAsync(CancellationToken.None);
        for (int check = 0; check < 400 && !logs.Text.Contains(line, StringComparison.Ordinal); check++)
            await Task.Delay(25);
        await worker.StopAsync(CancellationToken.None);

        logs.Lines.First(text => text.Contains(line, StringComparison.Ordinal)).Should().Contain("PostgresException 42P01")
            .And.Contain("at WoD.Sdk.Beta.Be.Scfd.Module.Engine.").And.NotContain("does not exist", "that is the exception's text");
    }

    private static async Task<EngineHost> StartAsync(ErrorLog logs)
    {
        var host = await EngineHost.StartAsync(services => services.AddSingleton<ILoggerProvider>(logs));
        var pipeline = (await host.RegisterAsync()).PipelineId;
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, WorkType.Capture));

        return host;
    }

    /// <summary>Keeps every error the engine logs, with the whole exception a sink would print.</summary>
    private sealed class ErrorLog : ILoggerProvider, ILogger
    {
        internal ConcurrentQueue<string> Lines { get; } = [];

        internal string Text => string.Join('\n', Lines);

        public ILogger CreateLogger(string categoryName)
        {
            return this;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel >= LogLevel.Error;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Lines.Enqueue(formatter(state, exception) + exception);
        }

        public void Dispose()
        {
        }
    }
}
