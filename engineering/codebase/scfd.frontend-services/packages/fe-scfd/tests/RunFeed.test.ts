import { flushPromises, mount } from '@vue/test-utils';
import { createFeedbackBus } from '@wod-sdk-beta/fe/feedback';
import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, type Component } from 'vue';
import { ScfdScopeConstants } from '../src/contracts';
import type { ScfdConsole } from '../src/admin';
import { consoleNow } from '../src/admin/scfdConsole/ConsoleClock';
import ContentSourceRunsTab from '../src/admin/scfdConsole/ContentSourceRunsTab.vue';
import PostAgePill from '../src/admin/scfdConsole/PostAgePill.vue';
import { PostDateKind } from '../src/admin/scfdConsole/PostDateKind';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import SubscribersPanel from '../src/admin/scfdConsole/SubscribersPanel.vue';
import { createScfdClient, type RunFeedListener } from '../src/kit';

/** The console over a scripted API and a run feed the test speaks for. */

const Source = '11111111-1111-4111-8111-111111111111';
const Since = '2026-12-01T00:00:00Z';
/** How often the console asks without the feed. */
const PollMs = 5000;
const Hour = 3_600_000;

/** What a run's change moves, and what a full refresh reads on top of it. */
const RunLists = ['/api/content-sources', '/api/pipelines', '/api/content-sources/overview', '/api/runs'];
const OtherLists = ['/api/content-publishers', '/api/subscriptions', '/api/tenants'];

const overview = {
  contentSourceId: Source,
  key: 'a_uz',
  name: 'A.uz',
  platformInstanceType: 'other',
  url: 'https://a.uz/',
  readMethod: 'page',
  isAvailable: true,
  status: 'healthy',
  contentSourceStatus: 'active',
  newPostsDaily: Array.from({ length: 14 }, () => 0),
  sections: [{ pipelineId: 'p1', name: 'p1', isCollecting: true, isPaused: false }],
  health: { hostKey: 'a.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};
const pipeline = {
  id: 'p1',
  contentSourceId: Source,
  scopeKey: '*',
  scope: { url: 'https://a.uz/p1', parameters: {} },
  name: 'p1',
  status: 'active',
  isPinned: true,
  aiModeType: 'off',
  limits: {},
  steps: {},
  schedules: [],
  createdAtUtc: Since,
};
const run = {
  id: 'r1',
  pipelineId: 'p1',
  type: 'capture',
  triggerType: 'schedule',
  status: 'queued',
  queuedAtUtc: Since,
  isAttentionNeeded: false,
  captured: 0,
  unchanged: 0,
  discovered: 0,
  failed: 0,
  pages: 0,
  requests: 0,
  bytes: 0,
};

/** A client over one source with one run, whose run feed answers to `say`. */
function serve() {
  const server = {
    runs: [run] as object[],
    pipelines: [pipeline] as object[],
    overviews: [overview] as object[],
    subscriptions: () => [] as object[],
    isDown: false,
    /** How far the server's clock is ahead of the device's (ms). */
    aheadMs: 0,
    /** The paths the server refuses this caller. */
    refused: [] as string[],
    hold: undefined as Promise<void> | undefined,
  };
  const calls: string[] = [];
  const listeners = new Set<RunFeedListener>();
  const pages: Record<string, () => unknown> = {
    '/api/content-sources': () => [{ id: Source, name: 'A.uz', status: 'active', isTurnedOn: true }],
    '/api/content-sources/overview': () => server.overviews,
    '/api/pipelines': () => server.pipelines,
    '/api/runs': () => server.runs,
    '/api/subscriptions': () => server.subscriptions(),
    [`/api/content-sources/${Source}/capabilities`]: () => ({
      contentSourceId: Source,
      workTypes: ['capture'],
      configuration: { displayName: 'A.uz', readinessType: 'ready', scopeSchema: {} },
    }),
    [`/api/content-sources/${Source}/runs`]: () => ({
      items: server.runs,
      pageSize: 50,
      totalCount: server.runs.length,
      counts: { all: server.runs.length, needsAttention: 0, pipelines: [] },
    }),
  };
  const fetch: typeof globalThis.fetch = async (input) => {
    const { pathname } = new URL(String(input), 'https://scfd.example.test');
    calls.push(pathname);
    // The answer is what the server held when it was asked.
    const refusal = server.isDown ? 503 : server.refused.includes(pathname) ? 403 : undefined;
    const answer = refusal
      ? Response.json({ title: 'No', status: refusal }, { status: refusal })
      : Response.json(
          { data: pages[pathname]?.() ?? [] },
          { headers: { Date: new Date(Date.now() + server.aheadMs).toUTCString() } },
        );
    await server.hold;
    return answer;
  };
  const subscribe = vi.fn((listener: RunFeedListener) => {
    listeners.add(listener);
    return () => listeners.delete(listener);
  });
  return {
    client: createScfdClient({ fetch, runFeed: { subscribe } }),
    server,
    subscribe,
    listeners,
    say: (tell: (listener: RunFeedListener) => void) => listeners.forEach(tell),
    change(status = 'running') {
      server.runs = [{ ...run, status }];
      listeners.forEach((listener) =>
        listener.onRunChanged({ runId: 'r1', pipelineId: 'p1', contentSourceId: Source, status: status as 'running' }),
      );
    },
    /** The lists asked since the last call, sorted. */
    asked: () => calls.splice(0).sort(),
  };
}

const wrappers: ReturnType<typeof mount>[] = [];
let visibility: DocumentVisibilityState = 'visible';
beforeEach(() => {
  visibility = 'visible';
  vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date', 'performance'] });
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.useRealTimers();
});

async function settle() {
  for (let turn = 0; turn < 8; turn++) await flushPromises();
}
async function wait(ms: number) {
  await vi.advanceTimersByTimeAsync(ms);
  await settle();
}
async function see(state: DocumentVisibilityState) {
  visibility = state;
  document.dispatchEvent(new Event('visibilitychange'));
  await settle();
}

/** Opens a session over the API, its run feed not connected yet. */
async function open({ client }: ReturnType<typeof serve>, options: Record<string, unknown> = {}, panel?: Component) {
  let session!: ScfdConsole;
  const Host = defineComponent({
    setup: () => () =>
      h(ScfdConsoleProvider, { client, isOperator: true, ...options } as never, {
        default: (slot: { session: ScfdConsole }) => {
          session = slot.session;
          return session.connected.value && panel ? h(panel, { source: overview }) : null;
        },
      }),
  });
  const wrapper = mount(Host, { attachTo: document.body });
  wrappers.push(wrapper);
  await settle();
  return { wrapper, session };
}

/** Opens a session whose run feed is connected and caught up. */
async function openLive(api: ReturnType<typeof serve>, options?: Record<string, unknown>, panel?: Component) {
  const opened = await open(api, options, panel);
  api.say((listener) => listener.onConnectionChanged(true));
  await wait(PollMs);
  api.asked();
  return opened;
}

describe('a console with a live run feed', () => {
  it('asks nothing on its timer, and reads the run’s lists when one changes', async () => {
    const api = serve();
    const { session } = await openLive(api);
    await wait(60_000);
    expect(api.asked()).toEqual([]);

    api.change('running');
    await wait(1000);

    expect(session.runsOf('p1').map((row) => row.status)).toEqual(['running']);
    expect(api.asked()).toEqual([...RunLists].sort());
  });

  it('draws the change on the Runs tab', async () => {
    const api = serve();
    const { wrapper } = await openLive(api, {}, ContentSourceRunsTab);
    const status = () => wrapper.get('[data-run-status]').attributes('data-run-status');
    expect(status()).toBe('queued');

    api.change('running');
    await wait(1000);
    expect(status()).toBe('running');
  });

  it('reads once for the changes that arrive together, and never more than the poll did', async () => {
    const api = serve();
    await openLive(api);
    for (let index = 0; index < 20; index++) api.change();
    await wait(1000);
    expect(api.asked()).toHaveLength(RunLists.length);

    for (let ms = 0; ms < 60_000; ms += 500) {
      api.change();
      await wait(500);
    }
    const aMinuteOfPolls = (60_000 / PollMs) * (RunLists.length + OtherLists.length);
    expect(api.asked().length).toBeLessThanOrEqual(aMinuteOfPolls);
  });

  it('reads only the runs and the overview for a run whose status is the one shown', async () => {
    const api = serve();
    await openLive(api);
    api.change('queued');
    await wait(1000);
    expect(api.asked()).toEqual(['/api/content-sources/overview', '/api/runs']);

    // A move among the counters still reads every list.
    api.change('running');
    api.change('running');
    await wait(PollMs);
    expect(api.asked()).toEqual([...RunLists].sort());
    api.change('running');
    await wait(PollMs);
    expect(api.asked()).toEqual(['/api/content-sources/overview', '/api/runs']);
  });

  it('reads the sources and pipelines again after their read failed, whatever the next change moves', async () => {
    const api = serve();
    const { session } = await openLive(api);
    api.server.isDown = true;
    api.change('running');
    await wait(1000);
    api.server.isDown = false;
    await session.retryRuns();
    api.asked();
    api.change('running');
    await wait(3000);
    expect(api.asked()).toEqual([...RunLists].sort());
  });

  it('reads again for a change that arrives while a refresh is out', async () => {
    const api = serve();
    const { session } = await openLive(api);
    let release!: () => void;
    api.server.hold = new Promise((resolve) => (release = resolve));
    const refreshed = session.refresh();
    await settle();
    api.change('completed');
    api.server.hold = undefined;
    await wait(1000);
    release();
    await refreshed;
    await settle();

    expect(session.runsOf('p1').map((row) => row.status)).toEqual(['completed']);
  });

  it('reads every run again after a resync', async () => {
    const api = serve();
    await openLive(api);
    api.say((listener) => listener.onResync());
    await wait(1000);
    expect(api.asked()).toEqual([...RunLists].sort());
  });

  it('asks nothing while hidden, and refreshes once it is seen again', async () => {
    const api = serve();
    const { session } = await openLive(api);
    await see('hidden');
    api.change('completed');
    await wait(60_000);
    expect(api.asked()).toEqual([]);

    await see('visible');
    expect(api.asked()).toEqual([...RunLists, ...OtherLists].sort());
    expect(session.runsOf('p1').map((row) => row.status)).toEqual(['completed']);
  });

  it('refreshes when it is seen again, whatever refresh from before a missed change is still out', async () => {
    const api = serve();
    const { session } = await openLive(api);
    let release!: () => void;
    api.server.hold = new Promise((resolve) => (release = resolve));
    const refreshed = session.refresh();
    await settle();
    await see('hidden');
    api.change('completed');
    await wait(1000);
    api.server.hold = undefined;
    await see('visible');
    release();
    await refreshed;
    await wait(PollMs);

    expect(session.runsOf('p1').map((row) => row.status)).toEqual(['completed']);
  });

  it('keeps the ages on screen growing while nothing changes', async () => {
    const api = serve();
    const now = Date.now();
    const at = (minutesAgo: number) => new Date(now - minutesAgo * 60_000).toISOString();
    api.server.runs = [{ ...run, status: 'completed', startedAtUtc: at(6), finishedAtUtc: at(5) }];
    const { wrapper } = await openLive(api, {}, ContentSourceRunsTab);
    expect(wrapper.get('table').text()).toContain('5 min');

    await wait(30 * 60_000);
    expect(api.asked()).toEqual([]);
    expect(wrapper.get('table').text()).toContain('35 min');
  });

  it('keeps the age on a post’s date pill growing too', async () => {
    const at = new Date(Date.now() - 5 * 60_000).toISOString();
    const Pill = defineComponent(
      () => () => h(PostAgePill, { at, kind: PostDateKind.Collected, variant: InertPillVariant.Frost }),
    );
    const { wrapper } = await openLive(serve(), {}, Pill);
    const pill = () => wrapper.get('[data-post-age]');
    expect([pill().text(), pill().attributes('aria-label')]).toEqual(['5 min', 'Collected 5 min ago']);

    await wait(30 * 60_000);
    expect([pill().text(), pill().attributes('aria-label')]).toEqual(['35 min', 'Collected 35 min ago']);
  });

  it('draws a run that ended as ended on the Runs tab, though that tab’s own read of the change failed', async () => {
    const api = serve();
    const at = (minutesAgo: number) => new Date(Date.now() - minutesAgo * 60_000).toISOString();
    api.server.runs = [{ ...run, status: 'running', startedAtUtc: at(5) }];
    const { wrapper } = await openLive(api, {}, ContentSourceRunsTab);
    const status = () => wrapper.get('[data-run-status]').attributes('data-run-status');
    expect(status()).toBe('running');

    api.server.refused = [`/api/content-sources/${Source}/runs`];
    api.server.runs = [{ ...run, status: 'completed', startedAtUtc: at(5), finishedAtUtc: at(0) }];
    api.say((listener) => listener.onResync());
    await wait(60_000);
    expect(status()).toBe('completed');
  });

  it('reads again once a source’s pause ended, for its end starts no run to tell of it', async () => {
    const api = serve();
    const pausedUntil = new Date(Date.now() + 2 * 60_000).toISOString();
    const paused = { ...overview, status: 'needsAttention', health: { ...overview.health, pausedUntil } };
    api.server.overviews = [paused];
    const { session } = await openLive(api);
    const state = () => session.overviewOf(Source)?.status;
    await wait(60_000);
    expect(api.asked()).toEqual([]);

    // The server names a pause only while it lasts.
    api.server.overviews = [overview];
    await wait(2 * 60_000);
    expect(state()).toBe('healthy');
    api.asked();
    await wait(10 * 60_000);
    expect(api.asked()).toEqual([]);
  });

  it('counts the end of a pause by the server when the device’s clock is behind', async () => {
    const api = serve();
    api.server.aheadMs = 2 * Hour;
    const pausedUntil = new Date(Date.now() + 2 * Hour + 2 * 60_000).toISOString();
    api.server.overviews = [{ ...overview, status: 'needsAttention', health: { ...overview.health, pausedUntil } }];
    const { session } = await openLive(api);
    api.server.overviews = [overview];
    await wait(3 * 60_000);
    expect(session.overviewOf(Source)?.status).toBe('healthy');
  });

  it('goes on reading each change after the device’s clock was set back', async () => {
    const api = serve();
    const { session } = await openLive(api);
    api.change('running');
    await wait(1000);

    vi.setSystemTime(Date.now() - 2 * Hour);
    api.change('completed');
    await wait(PollMs);
    expect(session.runsOf('p1').map((row) => row.status)).toEqual(['completed']);
  });

  it('takes the server’s time again once the device’s clock was set, with no change to tell of', async () => {
    const api = serve();
    api.server.aheadMs = -2 * Hour;
    await openLive(api);
    const serverNow = Date.now() - 2 * Hour;
    expect(Math.abs(consoleNow().getTime() - serverNow)).toBeLessThan(1000);

    vi.setSystemTime(serverNow);
    api.server.aheadMs = 0;
    await wait(2 * PollMs);
    expect(Math.abs(consoleNow().getTime() - Date.now())).toBeLessThan(1000);
    api.asked();
    await wait(60_000);
    expect(api.asked()).toEqual([]);
  });

  it('reads again after a scheduled time passed, for a slot with nothing to do starts no run', async () => {
    const api = serve();
    const due = (inMs: number) => {
      const nextDueAtUtc = new Date(Date.now() + inMs).toISOString();
      const schedule = { type: 'postFollowUpCapture', modeType: 'interval', every: 'PT10M', timeZone: 'UTC' };
      api.server.pipelines = [{ ...pipeline, schedules: [{ ...schedule, id: 's1', isEnabled: true, nextDueAtUtc }] }];
      return nextDueAtUtc;
    };
    due(2 * 60_000);
    const { session } = await openLive(api);
    const next = () => session.pipelineOf('p1')?.schedules[0]?.nextDueAtUtc;
    await wait(60_000);
    expect(api.asked()).toEqual([]);

    await wait(50_000);
    const later = due(10 * 60_000);
    await wait(60_000);
    expect(next()).toBe(later);

    // A slot nobody serves stays due: it is asked for, but never as often as the poll did.
    await wait(9 * 60_000);
    api.asked();
    await wait(10 * 60_000);
    const { length } = api.asked();
    expect(length).toBeGreaterThan(0);
    expect(length).toBeLessThanOrEqual(20 * RunLists.length);
  });

  it('asks nothing for the passed time of a source that no scheduler runs', async () => {
    const api = serve();
    const nextDueAtUtc = new Date(Date.now() - 60 * 60_000).toISOString();
    const schedule = { type: 'postFollowUpCapture', modeType: 'interval', every: 'PT10M', timeZone: 'UTC' };
    api.server.pipelines = [{ ...pipeline, schedules: [{ ...schedule, id: 's1', isEnabled: true, nextDueAtUtc }] }];
    // The overview leaves out a source that is turned off.
    for (const overviews of [
      [],
      [{ ...overview, isAvailable: false }],
      [{ ...overview, contentSourceStatus: 'retired' }],
    ]) {
      api.server.overviews = overviews;
      const { wrapper } = await openLive(api);
      await wait(5 * 60_000);
      expect(api.asked()).toEqual([]);
      wrapper.unmount();
    }
  });

  it('keeps up with a subscriber that reads on, for its reads start no run to tell of them', async () => {
    const api = serve();
    const readNow = () => [
      {
        id: 's1',
        tenantId: 't1',
        type: 'pipeline',
        pipelineId: 'p1',
        modeType: 'pull',
        status: 'active',
        rules: [],
        createdAtUtc: Since,
        lastReadAtUtc: new Date().toISOString(),
        pending: 0,
      },
    ];
    api.server.subscriptions = readNow;
    const { wrapper } = await openLive(api, {}, SubscribersPanel);
    await wait(10 * 60_000);
    expect(wrapper.get('[data-lag]').text()).toMatch(/^read (just now|1 min ago) · nothing waiting$/);
    // It asks for the subscriptions alone, and no oftener than the server notes a read.
    expect(new Set(api.asked())).toEqual(new Set(['/api/subscriptions']));
  });

  it('asks nothing again for a list the server refuses this caller', async () => {
    const api = serve();
    api.server.refused = ['/api/tenants'];
    const { session } = await openLive(api);
    expect(session.tenantState.value).toBe('unavailable');
    await wait(60_000);
    expect(api.asked()).toEqual([]);
  });

  it('asks again on its timer after a failed read, until one succeeds', async () => {
    const api = serve();
    const { session } = await openLive(api);
    api.server.isDown = true;
    api.change('completed');
    await wait(1000);
    expect(session.runsState.value).toBe('stale');

    api.server.isDown = false;
    await wait(PollMs);
    expect(session.runsState.value).toBe('ready');
    expect(session.runsOf('p1').map((row) => row.status)).toEqual(['completed']);
    api.asked();
    await wait(60_000);
    expect(api.asked()).toEqual([]);
  });
});

describe('a console that lost its run feed', () => {
  it('polls as before without a word, then catches up once when the feed is back', async () => {
    const api = serve();
    const feedback = createFeedbackBus();
    const notify = vi.spyOn(feedback, 'notify');
    const { session } = await openLive(api, { feedback });

    api.say((listener) => listener.onConnectionChanged(false));
    api.server.runs = [{ ...run, status: 'running' }];
    await wait(2 * PollMs);
    expect(api.asked()).toEqual([...RunLists, ...OtherLists, ...RunLists, ...OtherLists].sort());
    expect(session.runsOf('p1').map((row) => row.status)).toEqual(['running']);

    api.server.runs = [{ ...run, status: 'completed' }];
    api.say((listener) => listener.onConnectionChanged(true));
    await wait(1000);
    expect(api.asked()).toEqual([...RunLists].sort());
    expect(session.runsOf('p1').map((row) => row.status)).toEqual(['completed']);
    await wait(60_000);
    expect(api.asked()).toEqual([]);

    expect(notify).not.toHaveBeenCalled();
    expect([session.failure.value, session.notice.value]).toEqual([null, null]);
  });

  it('asks on its timer only for the lists the server lets this caller read, and for all when asked to', async () => {
    const api = serve();
    // What a tenant's key with posts:read alone may not read; the hub refuses it too.
    const refused = [...RunLists, ...OtherLists].filter(
      (path) => !['/api/content-sources', '/api/subscriptions'].includes(path),
    );
    api.server.refused = refused;
    const { session } = await open(api);
    api.asked();
    await wait(2 * PollMs);
    expect(api.asked()).toEqual(
      ['/api/content-sources', '/api/content-sources', '/api/subscriptions', '/api/subscriptions'].sort(),
    );
    expect(session.pipelineState.value).toBe('unavailable');

    api.server.refused = [];
    await session.refresh();
    expect(api.asked()).toEqual(expect.arrayContaining(refused));
    expect(session.pipelineState.value).toBe('ready');
  });

  it('polls from the start while the feed never connects', async () => {
    const api = serve();
    await open(api);
    api.asked();
    await wait(PollMs);
    expect(api.asked()).toEqual([...RunLists, ...OtherLists].sort());
  });
});

describe('the console’s one subscription', () => {
  it('ends when the console is unmounted, with the read it was about to make', async () => {
    const api = serve();
    const { wrapper } = await openLive(api);
    expect(api.subscribe).toHaveBeenCalledOnce();
    api.change('running');
    wrapper.unmount();
    expect(api.listeners.size).toBe(0);
    await wait(60_000);
    expect(api.asked()).toEqual([]);
  });

  it('ends when the session disconnects', async () => {
    const api = serve();
    const { session } = await openLive(api);
    session.disconnect();
    expect(api.listeners.size).toBe(0);
  });

  it('is not opened for a session that may not read runs, which the hub refuses', async () => {
    const api = serve();
    await open(api, { isOperator: false, permissions: [ScfdScopeConstants.postsRead] });
    expect(api.subscribe).not.toHaveBeenCalled();

    const tenant = serve();
    await open(tenant, { isOperator: false, permissions: [ScfdScopeConstants.pipelinesRead] });
    expect(tenant.subscribe).toHaveBeenCalledOnce();
  });
});
