using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Logging;

namespace Scfd.Tests.E2E;

/// <summary>Checks that no output of the running host carries an exception's message.</summary>
/// <remarks>It reads the process console and the static Serilog logger, so no other host runs beside it.</remarks>
[Collection(HostOutputCollection.Name)]
public sealed class ExceptionMessageTests
{
    [Fact]
    public async Task Host_ShouldKeepExceptionMessagesOutOfEveryOutput_WhenARequestAnEfCommandAndAWorkerThrow()
    {
        var planted = "planted-" + Guid.NewGuid().ToString("N");
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("exceptions");
        using var output = new HostOutput();
        var spans = new SpanRecorder();

        await using (var root = ScfdApiFixture.CreateHost(database, services: services =>
        {
            services.AddHostedService(_ => new ThrowingWorker(planted));
            services.Configure<HostOptions>(options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(spans));
        }))
        {
            using var client = output.AddTo(root).CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
            client.DefaultRequestHeaders.Add(ExceptionMessageProbeController.PlantedHeader, planted);

            using var thrown = await client.GetAsync("/api/_test/exception-messages/controller");
            using var query = await client.GetAsync("/api/_test/exception-messages/ef");

            thrown.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
            query.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
            await output.WaitForFileAsync("BackgroundService failed");
        }

        var file = output.ReadFile();
        var console = output.ReadConsole();

        file.Should().NotContain(planted);
        console.Should().NotContain(planted);
        spans.Text.Should().NotContain(planted);
        // An operator still finds the cause: each exception's type, the database's SQLSTATE and the frames.
        foreach (string written in new[] { file, console })
        {
            written.Should().Contain("BackgroundService failed").And.Contain("InvalidOperationException")
                .And.Contain("ArgumentException").And.Contain("PostgresException 22P02")
                .And.Contain(nameof(ExceptionMessageProbeController.ThrowFromController));
        }
        spans.Text.Should().Contain("exception.type").And.Contain(nameof(ExceptionMessageProbeController.ThrowFromController));
    }

    [Fact]
    public async Task Boot_ShouldKeepTheExceptionMessageOut_WhenAServiceFailsToStart()
    {
        var planted = "planted-" + Guid.NewGuid().ToString("N");
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("exceptions_boot");
        using var output = new HostOutput();

        await using (var root = ScfdApiFixture.CreateHost(database, services: services => services.AddHostedService(_ => new ThrowingStart(planted))))
        {
            var boot = () => output.AddTo(root).CreateClient();

            boot.Should().Throw<Exception>();
        }

        foreach (string written in new[] { output.ReadFile(), output.ReadConsole() })
            written.Should().NotContain(planted).And.Contain("Hosting failed to start").And.Contain("InvalidOperationException")
                .And.Contain(nameof(ThrowingStart));
    }

    [Fact]
    public async Task Process_ShouldReportTheTypeAndFramesOnly_WhenTheStartThrows()
    {
        // Npgsql names an unknown keyword in its message, as any connection string error may quote the string.
        const string planted = "plantedsecretkeyword";

        string written = await FailedStartAsync(new() { ["DB_CONNECTION"] = $"Host=127.0.0.1;Port=1;{planted}=1" });

        written.ToLowerInvariant().Should().NotContain(planted);
        written.Should().Contain("ArgumentException").And.Contain("NpgsqlConnectionStringBuilder");
    }

    [Theory]
    [InlineData("Scfd__Assets__Files__BaseAddress", null, "Unable to resolve service for type 'WoD.Sdk.Beta.Be.Files.Store.IFileStoreBroker'")]
    [InlineData("Scfd__Console__IsIdentityEnabled", "true", "DataProtection:KeysPath")]
    public async Task Process_ShouldNameTheMissingPiece_WhenASettingRefusesTheStart(string setting, string? value, string cause)
    {
        string written = await FailedStartAsync(new() { [setting] = value });

        written.Should().Contain(cause, "an operator cannot repair a start that hides what it lacks");
    }

    [Fact]
    public async Task Process_ShouldNameTheStoresLevel_WhenADeployedStartFindsAnotherOne()
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("exceptions_level", "UTF8");

        string written = await FailedStartAsync(new() { ["DB_CONNECTION"] = database, ["DEPLOY_ENVIRONMENT"] = "dev" });

        written.Should().Contain("The database does not match this build").And.Contain("scfd");
    }

    [Fact]
    public void CrashReport_ShouldSayWhyAStartWasRefused_ButQuoteNoFailedScript()
    {
        var refused = new AppException(AppErrorFactory.Conflict("Set 'scfd': migration 112 changed since it ran."));
        var failed = new AppException(AppError.Of(AppErrorType.Unexpected, "112 failed: planted row", null));
        var invalid = new OptionsValidationException("feed", typeof(object), ["A subscriber must buffer at least one change."]);

        ExceptionText.OfCrash(refused).Should().Contain("migration 112 changed since it ran");
        ExceptionText.OfCrash(failed).Should().Contain(nameof(AppException)).And.NotContain("planted");
        ExceptionText.OfCrash(invalid).Should().Contain("A subscriber must buffer at least one change.");
        ExceptionText.Of(refused).Should().NotContain("112", "a log event says it only where its call site passes it on");
    }

    [Theory]
    [InlineData("value")]
    [InlineData("list")]
    [InlineData("scope")]
    [InlineData("scope text")]
    [InlineData("scope exception")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1848", Justification = "The scopes and events under test are the ones third-party code writes by hand.")]
    public void Logger_ShouldKeepTheMessageOut_WhereverAnEventCarriesTheException(string carrier)
    {
        const string planted = "planted-text";
        var error = new InvalidOperationException(planted, new ArgumentException(planted));
        var sink = new RecordingLogger();
        using var factory = new RedactingLoggerFactory(sink);
        var logger = factory.CreateLogger("test");

        using (carrier switch
        {
            "scope" => logger.BeginScope(new Dictionary<string, object?> { ["Error"] = error, ["RunId"] = 7 }),
            "scope text" => logger.BeginScope("run {RunId} after {Error}", 7, error),
            "scope exception" => logger.BeginScope(error),
            _ => null,
        })
            logger.Log(LogLevel.Error, "run {RunId} failed: {Errors}", 7,
                carrier switch { "value" => error, "list" => new List<InvalidOperationException> { error }, _ => "stopped" });

        sink.Text.Should().NotContain(planted).And.Contain("InvalidOperationException").And.Contain("ArgumentException").And.Contain("RunId=7");
    }

    /// <summary>Starts the host's process with a store nobody listens on, and returns all it wrote before exit 1.</summary>
    /// <param name="environment">The settings to add; a null value takes one out.</param>
    private static async Task<string> FailedStartAsync(Dictionary<string, string?> environment)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Scfd.Api.dll"));
        start.ArgumentList.Add("--urls=http://127.0.0.1:0");
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=none;Username=none";
        start.Environment["Scfd__Worker__Enabled"] = "false";
        start.Environment["Scfd__Assets__Files__BaseAddress"] = "http://127.0.0.1:1";
        start.Environment["Scfd__Assets__Files__ApiKey"] = "synthetic";
        foreach (var (name, value) in environment)
            start.Environment[name] = value;

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        try
        {
            await process.WaitForExitAsync(deadline.Token);
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }

        string written = await output + await error;
        process.ExitCode.Should().Be(1, written);

        return written;
    }

    /// <summary>Holds what a structured sink would write: each event's and each scope's text and values.</summary>
    private sealed class RecordingLogger : ILoggerFactory, ILogger
    {
        private readonly List<string> _written = [];

        public string Text => string.Join('\n', _written);

        public ILogger CreateLogger(string categoryName) => this;

        public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException();

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            Write(state);

            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            _written.Add(formatter(state, exception));
            Write(state);
        }

        private void Write(object? state)
        {
            _written.Add(state?.ToString() ?? string.Empty);
            foreach (var (name, value) in state as IEnumerable<KeyValuePair<string, object?>> ?? [])
                _written.Add($"{name}={(value is IEnumerable<object> items ? string.Join(' ', items) : value)}");
        }
    }

    /// <summary>A worker that fails the way an unguarded loop does.</summary>
    private sealed class ThrowingWorker(string text) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Yield();

            throw new InvalidOperationException(text);
        }
    }

    private sealed class ThrowingStart(string text) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => throw new InvalidOperationException(text);

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    /// <summary>Holds every name, tag and event of the spans as they end, as an exporter would receive them.</summary>
    private sealed class SpanRecorder : BaseProcessor<Activity>
    {
        private readonly ConcurrentQueue<string> _written = new();

        public string Text => string.Join('\n', _written);

        public override void OnEnd(Activity data)
        {
            _written.Enqueue($"{data.DisplayName} {data.StatusDescription}");
            foreach (var tag in data.TagObjects)
                _written.Enqueue($"{tag.Key}={tag.Value}");
            foreach (var added in data.Events)
                foreach (var tag in added.Tags)
                    _written.Enqueue($"{added.Name} {tag.Key}={tag.Value}");
        }
    }

    /// <summary>The console and a file sink of one host; the file renders every property and the exception.</summary>
    private sealed class HostOutput : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"scfd-host-{Guid.NewGuid():N}.log");
        private readonly TextWriter _out = Console.Out;
        private readonly TextWriter _error = Console.Error;
        private readonly StringWriter _console = new();

        public HostOutput()
        {
            var written = TextWriter.Synchronized(_console);
            Console.SetOut(written);
            Console.SetError(written);
        }

        /// <summary>Adds the file sink to the host, as a target's settings file would.</summary>
        public WebApplicationFactory<Program> AddTo(WebApplicationFactory<Program> host) =>
            host.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    // The test runner's dependency list does not hold the sink's assembly, so the section names it.
                    ["Serilog:Using:0"] = "Serilog.Sinks.File",
                    ["Serilog:WriteTo:0:Name"] = "File",
                    ["Serilog:WriteTo:0:Args:path"] = _path,
                    ["Serilog:WriteTo:0:Args:formatter"] = "Serilog.Formatting.Json.JsonFormatter, Serilog",
                })));

        public string ReadConsole() => _console.ToString();

        public string ReadFile()
        {
            using var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(file);

            return reader.ReadToEnd();
        }

        public async Task WaitForFileAsync(string text)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            while (!File.Exists(_path) || !ReadFile().Contains(text, StringComparison.Ordinal))
                await Task.Delay(100, deadline.Token);
        }

        public void Dispose()
        {
            Console.SetOut(_out);
            Console.SetError(_error);
            File.Delete(_path);
        }
    }
}

/// <summary>Runs the host-output tests alone: they read what every host in the process would write to.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HostOutputCollection
{
    /// <summary>Holds the name of the collection.</summary>
    public const string Name = "host-output";
}
