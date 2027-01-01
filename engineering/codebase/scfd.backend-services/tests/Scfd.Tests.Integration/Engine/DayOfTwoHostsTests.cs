using System.Diagnostics;
using System.Globalization;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Plays one scheduled day with the real worker of one host, and of two hosts that share a database.</summary>
public sealed class DayOfTwoHostsTests
{
    private const string Staged = "staged.uz";
    private const string Plain = "plain.uz";
    private const string Broken = "broken.uz";
    private const int Hours = 25;

    /// <summary>Each line is a run with its slot, or a total; two plays of the day are compared line by line.</summary>
    private const string Rows = """
        SELECT ARRAY(
          SELECT 'run '||s.url||' '||r.type||' '||to_char(r.scheduled_for AT TIME ZONE 'UTC','DD HH24:MI')||' '||r.status||' '||COALESCE(r.completion_reason_type,'-')||' failed '||r.failed
            FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id JOIN scfd.content_sources s ON s.id=p.content_source_id
          UNION ALL SELECT 'schedule '||s.url||' '||e.type||' '||e.is_enabled||' '||COALESCE(e.next_due_at::text,'-')||' '||COALESCE(e.last_queued_at::text,'-')||' '||COALESCE(p.auto_off_failures::text,'-')
            FROM scfd.schedules e JOIN scfd.pipelines p ON p.id=e.pipeline_id JOIN scfd.content_sources s ON s.id=p.content_source_id
          UNION ALL SELECT 'items '||r.type||' '||w.state||' after '||w.attempts||': '||count(*) FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id GROUP BY r.type,w.state,w.attempts
          UNION ALL SELECT 'post '||l.url||' '||l.status||' '||p.status||' at '||p.revision||' '||(p.base->>'text') FROM scfd.post_links l JOIN scfd.posts p ON p.id=l.post_id
          UNION ALL SELECT 'captures '||l.url||': '||count(*) FROM scfd.captures c JOIN scfd.post_links l ON l.id=c.link_id GROUP BY l.url
          UNION ALL SELECT 'events '||type||': '||count(*) FROM scfd.subscription_event GROUP BY type
          UNION ALL SELECT 'listing '||url||' '||detail_state||' '||detail_attempts FROM scfd.discoveries
          UNION ALL SELECT 'sums '||sum(requests)||' '||sum(captured)||' '||sum(new_posts)||' '||sum(discovered) FROM scfd.runs
          ORDER BY 1)
        """;

    /// <summary>Each line is a run that has not ended, an item it waits for, or a host's lane.</summary>
    private const string Open = """
        SELECT ARRAY(
          SELECT 'run '||type||' '||status||' of '||scheduled_for FROM scfd.runs WHERE status IN ('queued','running','paused')
          UNION ALL SELECT 'item '||step||' '||state||' '||COALESCE(outcome,'-')||' due '||due_at||' not before '||not_before||' '||target FROM scfd.work_item WHERE state IN ('queued','running')
          UNION ALL SELECT 'lane '||host_key||' '||lane||' paused until '||COALESCE(paused_until::text,'-') FROM scfd.host_lane
          UNION ALL SELECT 'schedule '||type||' next '||next_due_at FROM scfd.schedules WHERE is_enabled)
        """;

    [Fact]
    public async Task Day_ShouldLeaveTheRowsOfOneHost_WhenTwoHostsTickAndReadAtOnce()
    {
        string[][] days = await Task.WhenAll(PlayAsync(hosts: 1), PlayAsync(hosts: 2));

        days[0].Should().NotContainNulls();
        days[1].Should().Equal(days[0], "a second host adds hands and no work");
        foreach (string kind in new[] { "capture", "check", "refresh", "post_preview_capture", "post_follow_up_capture" })
            days[0].Should().Contain(line => line.StartsWith("run ", StringComparison.Ordinal) && line.Contains($" {kind} ", StringComparison.Ordinal));
        days[0].Should().Contain(line => line.StartsWith("schedule https://broken", StringComparison.Ordinal) && line.EndsWith(" 4", StringComparison.Ordinal), "the broken site went off");
    }

    /// <summary>Plays the day hour by hour, each until nothing is due or running; returns its rows.</summary>
    private static async Task<string[]> PlayAsync(int hosts)
    {
        var logs = new FakeLogCollector();
        await using var host = await EngineHost.StartAsync(services =>
        {
            services.AddSingleton<ILoggerProvider>(new FakeLoggerProvider(logs));
            services.Configure<ScfdEngineOptions>(options => options.AutoOffAfter = 4);
        });
        Publish(host);
        await host.RegisterAsync(Staged, schedules:
        [
            Every(WorkType.PostPreviewCapture, 120) with { Stage = new() },
            Every(WorkType.PostFollowUpCapture, 60) with { Stage = new() { BatchSize = 3, Parallel = 3 } },
            Every(WorkType.Check, 360),
        ]);
        await host.RegisterAsync(Plain, schedules:
        [
            Every(WorkType.Capture, 180), Every(WorkType.Refresh, 480),
            new() { Type = WorkType.Check, ModeType = ScheduleModeType.Cron, Cron = "0 21 * * *", TimeZone = "Asia/Tashkent" },
        ]);
        await host.RegisterAsync(Broken, schedules: [Every(WorkType.Capture, 60)]);
        var processes = Enumerable.Range(1, hosts).Select(number => host.NewProcess("host " + number)).ToList();
        var workers = processes.Select(NewWorker).ToList();
        await Task.WhenAll(workers.Select(worker => worker.StartAsync(CancellationToken.None)));

        try
        {
            for (int hour = 0; hour < Hours; hour++)
            {
                if (hour > 0)
                    host.Clock.Advance(TimeSpan.FromHours(1));
                var waited = Stopwatch.StartNew();
                while (await host.ScalarAsync<bool>("""
                    SELECT EXISTS(SELECT 1 FROM scfd.runs WHERE status IN ('queued','running','paused'))
                      OR EXISTS(SELECT 1 FROM scfd.schedules WHERE is_enabled AND COALESCE(next_due_at,@now)<=@now)
                      OR EXISTS(SELECT 1 FROM scfd.pipelines p WHERE auto_off_at IS NULL AND (SELECT count(*) FROM scfd.runs r WHERE r.pipeline_id=p.id AND r.status='failed')>=4)
                    """, ("now", host.Clock.GetUtcNow())))
                {
                    if (waited.Elapsed > TimeSpan.FromSeconds(60))
                        throw new TimeoutException($"Hour {hour} of {hosts} hosts does not end:\n{string.Join('\n', await host.ScalarAsync<string[]>(Open))}");

                    await Task.Delay(20);
                }
            }
            // Read before the workers stop: a stop cancels the statement a tick is in.
            logs.GetSnapshot().Where(record => record.Level >= LogLevel.Warning).Select(record => $"{record.Message} {record.Exception}")
                .Should().OnlyContain(message => message.Contains("schedules off after 4 failed runs", StringComparison.Ordinal), "no tick, claim or result failed, a deadlock included");
        }
        finally
        {
            await Task.WhenAll(workers.Select(worker => worker.StopAsync(CancellationToken.None)));
            workers.ForEach(worker => worker.Dispose());
            foreach (var process in processes)
                await process.DisposeAsync();
        }

        return await host.ScalarAsync<string[]>(Rows);
    }

    private static ScfdWorker NewWorker(ServiceProvider process)
    {
        return new(process.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new ScfdEngineOptions { PollInterval = TimeSpan.FromMilliseconds(20), ParallelSlots = 2, AutoOffAfter = 4 }),
            process.GetRequiredService<IUtcClock>(), TimeProvider.System, process.GetRequiredService<ILogger<ScfdWorker>>());
    }

    private static ScheduleDeclaration Every(WorkType type, int minutes)
    {
        return new() { Type = type, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(minutes) };
    }

    /// <summary>Publishes sites whose pages follow the clock: ads come, change their text and go.</summary>
    private static void Publish(EngineHost host)
    {
        int Hour()
        {
            return (int)(host.Clock.GetUtcNow() - new DateTimeOffset(2026, 10, 27, 10, 0, 0, TimeSpan.Zero)).TotalHours;
        }

        foreach (string site in new[] { Staged, Plain })
        {
            string catalog = $"https://{site}/sitemap.xml";
            host.Fetcher.Set(catalog, (_, _) => Task.FromResult(host.Fetcher.Response(catalog, "<urlset>" + string.Concat(Enumerable.Range(1, 4 + Hour() / 4)
                .Select(ad => $"<url><loc>https://{site}/events/{ad}</loc><lastmod>{new DateTime(2026, 10, 1).AddDays(Version(ad, Hour())):yyyy-MM-dd}</lastmod></url>")) + "</urlset>", "application/xml")));
            foreach (int ad in Enumerable.Range(1, 12))
            {
                string url = $"https://{site}/events/{ad}";
                host.Fetcher.Set(url, (_, _) => Task.FromResult(ad <= 2 && Hour() >= 6 * ad ? host.Fetcher.Response(url, "gone", status: 404) : host.Fetcher.Response(url, $$"""
                    <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event","name":"Event {{ad}} of {{site}}",
                    "description":"Version {{Version(ad, Hour())}} of number {{ad}}.","startDate":"2026-12-{{(ad + 10).ToString(CultureInfo.InvariantCulture)}}T19:00:00+05:00"}</script></html>
                    """)));
            }
        }
        host.Fetcher.Set($"https://{Broken}/sitemap.xml", (_, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.HttpError, ResourceUsage = new() { Requests = 1 }, Message = "Scripted",
        }));
    }

    private static int Version(int ad, int hour)
    {
        return ad % 3 == 0 ? hour / 5 : 0;
    }
}
