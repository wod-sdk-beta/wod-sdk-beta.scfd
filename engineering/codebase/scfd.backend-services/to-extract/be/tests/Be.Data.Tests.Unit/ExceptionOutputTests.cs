using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Observability.Logging;

namespace Be.Data.Tests.Unit;

/// <summary>Checks that a log event, a scope and the crash report keep an exception's type and drop its message.</summary>
public sealed class ExceptionOutputTests
{
    [Fact]
    public void CrashReport_ShouldSayWhyAStartWasRefused_ButQuoteNoFailedScript()
    {
        var refused = new AppException(AppErrorFactory.Conflict("Set 'orders': migration 112 changed since it ran."));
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

    [Fact]
    public void Logger_ShouldKeepOnlyTheMessagesTheHostNamed_WhenTheBuilderKeepsExceptionMessagesOut()
    {
        const string refusal = "Orders refuses to start: Orders:Region is missing.";
        var sink = new RecordingLogger();
        var builder = WebApplication.CreateEmptyBuilder(new());
        builder.Services.AddSingleton<ILoggerFactory>(sink);

        builder.KeepExceptionMessagesOut("Orders refuses to start");

        using var services = builder.Services.BuildServiceProvider();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("test");
        Fail(logger, new InvalidOperationException(refusal));
        Fail(logger, new InvalidOperationException("planted-text"));
        Fail(logger, new ArgumentException("Orders refuses to start on planted-text"));

        sink.Text.Should().Contain(refusal).And.Contain("ArgumentException").And.NotContain("planted-text");
        ExceptionText.OfCrash(new InvalidOperationException(refusal)).Should().Contain(refusal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void KeepExceptionMessagesOut_ShouldThrow_WhenARefusalStartIsBlank(string start)
    {
        var builder = WebApplication.CreateEmptyBuilder(new());
        builder.Services.AddLogging();

        builder.Invoking(host => host.KeepExceptionMessagesOut(start)).Should().Throw<ArgumentException>("a blank start keeps every message");
    }

    private static void Fail(ILogger logger, Exception error)
    {
        logger.Log(LogLevel.Error, default, "stopped", error, static (written, thrown) => $"{written}: {thrown}");
    }

    /// <summary>Holds what a structured sink would write: each event's and each scope's text and values.</summary>
    private sealed class RecordingLogger : ILoggerFactory, ILogger
    {
        private readonly List<string> _written = [];

        public string Text => string.Join('\n', _written);

        public ILogger CreateLogger(string categoryName)
        {
            return this;
        }

        public void AddProvider(ILoggerProvider provider)
        {
            throw new NotSupportedException();
        }

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            Write(state);

            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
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
}
