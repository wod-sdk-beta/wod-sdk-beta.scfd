using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.Tagging;

/// <summary>What the tagging worker writes to the log while its passes fail, and when it is switched off.</summary>
public sealed class PostTagsWorkerLogTests
{
    private const string Secret = "post text in an exception message";

    [Fact]
    public async Task Worker_ShouldWriteOneLinePerFailureName_AndOneRecovery()
    {
        var broker = new ScriptedBroker(
        [
            .. Enumerable.Range(0, 10).Select(_ => (Exception?)new TimeoutException(Secret)),
            new InvalidOperationException(Secret),
            null,
            null,
        ]);
        var logger = new FakeLogger<PostTagsWorker>();
        using var worker = Worker(broker, logger, isEngineEnabled: true, isTagsEnabled: true);

        await worker.StartAsync(CancellationToken.None);
        await broker.Played.WaitAsync(TimeSpan.FromSeconds(30));
        await worker.StopAsync(CancellationToken.None);

        var records = logger.Collector.GetSnapshot();
        records.Select(record => record.Id.Id).Should().Equal(1403, 1403, 1404);
        records.Select(record => record.Level).Should().Equal(LogLevel.Error, LogLevel.Error, LogLevel.Information);
        records[0].GetStructuredStateValue("ExceptionType").Should().Be(nameof(TimeoutException));
        records[1].GetStructuredStateValue("ExceptionType").Should().Be(nameof(InvalidOperationException));
        records[1].GetStructuredStateValue("FailureCount").Should().Be("11");
        records[2].GetStructuredStateValue("FailureCount").Should().Be("11");
        records[2].GetStructuredStateValue("SuppressedCount").Should().Be("9");
        records.Should().OnlyContain(record => record.Exception == null && !record.Message.Contains(Secret, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, true, "Scfd:Worker:Enabled")]
    [InlineData(true, false, "Scfd:Processing:Tags:Enabled")]
    public async Task Worker_ShouldNameTheSettingOnce_WhenItIsSwitchedOff(
        bool isEngineEnabled,
        bool isTagsEnabled,
        string settingKey)
    {
        var logger = new FakeLogger<PostTagsWorker>();
        using var worker = Worker(new ScriptedBroker([]), logger, isEngineEnabled, isTagsEnabled);

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(30));

        var record = logger.Collector.GetSnapshot().Should().ContainSingle().Which;
        record.Id.Id.Should().Be(1001);
        record.GetStructuredStateValue("WorkerType").Should().Be("PostTagsWorker");
        record.GetStructuredStateValue("SettingKey").Should().Be(settingKey);
    }

    private static PostTagsWorker Worker(
        IPostTagsBroker broker,
        ILogger<PostTagsWorker> logger,
        bool isEngineEnabled,
        bool isTagsEnabled)
    {
        var options = Options.Create(new PostTagsOptions { Enabled = isTagsEnabled, PollInterval = TimeSpan.FromMilliseconds(1) });
        var scopes = new ServiceCollection().AddSingleton(broker).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        return new PostTagsWorker(scopes, new PostTagsGate(options, new ComposedRunner()), options,
            Options.Create(new ScfdEngineOptions { Enabled = isEngineEnabled }), SystemUtcClock.Instance, TimeProvider.System, logger);
    }

    private sealed class ComposedRunner : IServiceProviderIsService
    {
        public bool IsService(Type serviceType)
        {
            return serviceType == typeof(IAiRunner);
        }
    }

    /// <summary>Plays one outcome per pass, then holds the worker until it stops.</summary>
    private sealed class ScriptedBroker(IReadOnlyList<Exception?> passes) : IPostTagsBroker
    {
        private readonly TaskCompletionSource _played = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _next;

        internal Task Played => _played.Task;

        public async Task<int> ProcessDueAsync(CancellationToken cancellationToken = default)
        {
            if (_next < passes.Count)
                return passes[_next++] is { } failure ? throw failure : 0;

            _played.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);

            return 0;
        }

        public Task<Result<PostTagsRunModel>> RunAsync(
            Guid postId,
            bool dryRun = false,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<Result<int>> BackfillAsync(PostTagsBackfillRequest request, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<Result<PostTagsReportModel>> ReportAsync(DateTimeOffset? sinceUtc = null, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}
