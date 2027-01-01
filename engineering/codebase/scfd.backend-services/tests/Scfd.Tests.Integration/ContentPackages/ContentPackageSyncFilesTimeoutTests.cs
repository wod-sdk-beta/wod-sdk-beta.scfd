using System.Collections.Concurrent;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>A Files call that takes too long fails the sync like any other one; a caller's cancellation does not.</summary>
public sealed class ContentPackageSyncFilesTimeoutTests
{
    private const string Marker = "planted-marker-4c1e";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
    private readonly ScopedErrors _errors = new();

    [Theory]
    [InlineData("lookup", true)]
    [InlineData("upload", true)]
    [InlineData("restore", true)]
    [InlineData("read", true)]
    [InlineData("lookup", false)]
    [InlineData("upload", false)]
    [InlineData("restore", false)]
    [InlineData("read", false)]
    public async Task Sync_ShouldFailAtTheLogosStageWithOneSafeEvent_WhenAFilesCallTimesOut(string call, bool isClientTimeout)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(connectionString);
        // HttpClient reports its own timeout as a cancellation nobody asked for, and its message can name the URL.
        Action timeOut = isClientTimeout
            ? () => throw new TaskCanceledException($"https://files.invalid/{Marker}", new TimeoutException(Marker))
            : () => host.Parts.FileStore.IsSilent = host.Parts.FileUploads.IsSilent = true;
        switch (call)
        {
            case "upload":
                host.Parts.FileUploads.Called = timeOut;
                break;
            case "lookup":
                await host.SyncedAsync();
                host.Parts.FileStore.Called = timeOut;
                break;
            default:
                await host.SyncedAsync();
                if (call == "restore")
                {
                    var logo = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT logo_file_id FROM scfd.content_publishers");
                    await host.Parts.Files.Store.DeleteAsync(new FileId(logo));
                }

                var calls = 0;
                // The lookup answers; the restore or the read that follows it times out.
                host.Parts.FileStore.Called = () =>
                {
                    if (++calls == 2)
                        timeOut();
                };
                break;
        }

        host.Parts.Sql.Reset();
        if (!isClientTimeout)
            host.Services.GetRequiredService<IOptions<ScfdModuleOptions>>().Value.SyncFilesTimeout = TimeSpan.FromMilliseconds(50);

        var error = (await host.SyncAsync().WaitAsync(TimeSpan.FromSeconds(30))).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        error.ContentPublisherKey.Should().Be(new OrganizationKey(OlxConstants.OrganizationKey));
        host.Parts.Sql.Statements.Should().NotContain(statement => statement.Sql.Contains("pg_advisory", StringComparison.Ordinal)
            || statement.Sql.Contains("INSERT", StringComparison.Ordinal) || statement.Sql.Contains("UPDATE", StringComparison.Ordinal));
        var logged = _errors.Events.Should().ContainSingle().Subject;
        logged.Id.Should().Be(2103);
        logged.ExceptionType.Should().Be(nameof(TaskCanceledException));
        logged.Text.Should().NotContain(Marker).And.NotContain("files.invalid");
        logged.Exception.Should().BeNull();
    }

    [Fact]
    public async Task Sync_ShouldStopAtTheFirstLogo_WhenFilesDoesNotAnswerAndEveryLogoIsStored()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        var lookups = host.Parts.FileStore.Lookups;
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        host.Parts.FileStore.IsSilent = true;
        host.Services.GetRequiredService<IOptions<ScfdModuleOptions>>().Value.SyncFilesTimeout = TimeSpan.FromMilliseconds(50);

        var error = (await host.SyncAsync().WaitAsync(TimeSpan.FromSeconds(30))).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        (host.Parts.FileStore.Lookups - lookups).Should().Be(1, "the first call without an answer ends the sync");
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sync_ShouldStayCancelledAndLogNoError_WhenTheCallerCancelsDuringAFilesCall(bool isAnsweredAtOnce)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(connectionString);
        using var shutdown = new CancellationTokenSource();
        host.Parts.FileUploads.Called = () =>
        {
            shutdown.Cancel();
            host.Parts.FileUploads.IsSilent = !isAnsweredAtOnce;
            if (isAnsweredAtOnce)
                shutdown.Token.ThrowIfCancellationRequested();
        };

        var sync = () => host.SyncAsync(shutdown.Token).WaitAsync(TimeSpan.FromSeconds(30));

        await sync.Should().ThrowAsync<OperationCanceledException>();
        _errors.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task Sync_ShouldFailAtTheLogosStage_WhenALookupAnswersAfterItsDeadline()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(connectionString);
        await host.SyncedAsync();
        host.Parts.FileStore.IsLate = true;
        host.Services.GetRequiredService<IOptions<ScfdModuleOptions>>().Value.SyncFilesTimeout = TimeSpan.FromMilliseconds(50);

        var error = (await host.SyncAsync().WaitAsync(TimeSpan.FromSeconds(30))).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
    }

    [Fact]
    public async Task Sync_ShouldStayCancelledAndLogNoError_WhenAFailedLookupAnswersAfterTheCallerCancelled()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(connectionString);
        await host.SyncedAsync();
        using var shutdown = new CancellationTokenSource();
        host.Parts.FileStore.Called = shutdown.Cancel;
        host.Parts.FileStore.Script = _ => Result<FileModel>.Fail(AppErrorFactory.ExternalUnavailable("Files is down."));

        var sync = () => host.SyncAsync(shutdown.Token).WaitAsync(TimeSpan.FromSeconds(30));

        await sync.Should().ThrowAsync<OperationCanceledException>();
        _errors.Events.Should().BeEmpty();
    }

    private Task<SyncHost> StartAsync(string connectionString)
    {
        return SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock,
            configure: services => services.AddLogging(logging => logging.AddProvider(_errors)));
    }

    /// <summary>Records each event at <c>Error</c> or above with what its scopes add to it.</summary>
    private sealed class ScopedErrors : ILoggerProvider, ISupportExternalScope
    {
        private readonly ConcurrentQueue<LoggedError> _events = new();
        private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

        internal IReadOnlyList<LoggedError> Events => [.. _events];

        public ILogger CreateLogger(string categoryName)
        {
            return new Recorder(this);
        }

        public void SetScopeProvider(IExternalScopeProvider scopeProvider)
        {
            _scopes = scopeProvider;
        }

        public void Dispose()
        {
        }

        internal sealed record LoggedError(
            int Id,
            object? ExceptionType,
            string Text,
            Exception? Exception);

        private sealed class Recorder(ScopedErrors owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            {
                return owner._scopes.Push(state);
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
                if (!IsEnabled(logLevel))
                    return;

                List<KeyValuePair<string, object?>> properties =
                    state is IReadOnlyList<KeyValuePair<string, object?>> own ? [.. own] : [];
                owner._scopes.ForEachScope((scope, into) =>
                {
                    if (scope is IEnumerable<KeyValuePair<string, object>> pairs)
                        into.AddRange(pairs.Select(pair => KeyValuePair.Create(pair.Key, (object?)pair.Value)));
                }, properties);
                var text = string.Join('\n', [formatter(state, exception), .. properties.Select(pair => $"{pair.Key}={pair.Value}")]);
                owner._events.Enqueue(new LoggedError(
                    eventId.Id, properties.FirstOrDefault(pair => pair.Key == "ExceptionType").Value, text, exception));
            }
        }
    }
}
