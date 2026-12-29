import { flushPromises, mount } from '@vue/test-utils';
import { createFeedbackBus } from '@wod-sdk-beta/fe/feedback';
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, type Component } from 'vue';
import type { ScfdConsole } from '../src/admin';
import AvailableContentSources from '../src/admin/scfdConsole/AvailableContentSources.vue';
import ContentSourcePipelinesTab from '../src/admin/scfdConsole/ContentSourcePipelinesTab.vue';
import ContentSourceRunsTab from '../src/admin/scfdConsole/ContentSourceRunsTab.vue';
import ContentSourcesGallery from '../src/admin/scfdConsole/ContentSourcesGallery.vue';
import HomePanel from '../src/admin/scfdConsole/HomePanel.vue';
import PipelineDiscoveries from '../src/admin/scfdConsole/PipelineDiscoveries.vue';
import PipelinePanel from '../src/admin/scfdConsole/PipelinePanel.vue';
import PipelinesPanel from '../src/admin/scfdConsole/PipelinesPanel.vue';
import PostPanel from '../src/admin/scfdConsole/PostPanel.vue';
import ProcessingPasses from '../src/admin/scfdConsole/ProcessingPasses.vue';
import RunAuditPanel from '../src/admin/scfdConsole/RunAuditPanel.vue';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import SubscribersPanel from '../src/admin/scfdConsole/SubscribersPanel.vue';
import { PipelinePollMs } from '../src/admin/scfdConsole/UsePipelineStages';
import type { ScheduleModel } from '../src/contracts';
import { createScfdClient } from '../src/kit';
import { StageLimits } from './StageLimits';
import { loadViews } from './LoadedViews';

beforeAll(loadViews);

/** The console over a session that reads and writes a scripted API, one answer per route. */

const Source = '11111111-1111-4111-8111-111111111111';
const Since = '2026-12-01T00:00:00Z';

/** Answers one route; `n` counts its calls from 1. */
type Route = (init: RequestInit | undefined, n: number) => Response | Promise<Response>;

interface Call {
  readonly key: string;
  readonly query: string;
  readonly body?: Record<string, unknown>;
}

const ok = (data: unknown) => Response.json({ data });
const failed = (status = 500) => Response.json({ title: 'Down', status }, { status });
/** Never answers, and ends only when the read is cancelled or times out. */
const hang = (init?: RequestInit) =>
  new Promise<Response>((_, reject) =>
    init?.signal?.addEventListener('abort', () => reject(init.signal!.reason as Error), { once: true }),
  );

function pipelineOf(id: string, change: object = {}) {
  return {
    id,
    contentSourceId: Source,
    scopeKey: '*',
    scope: { url: `https://a.uz/${id}`, parameters: {} },
    name: id,
    status: 'active',
    isPinned: true,
    aiModeType: 'off',
    limits: {},
    steps: {},
    schedules: [],
    createdAtUtc: Since,
    ...change,
  };
}
function runOf(id: string, change: object = {}) {
  return {
    id,
    pipelineId: 'p1',
    type: 'capture',
    status: 'completed',
    queuedAtUtc: '2026-12-22T00:00:00Z',
    finishedAtUtc: '2026-12-22T00:05:00Z',
    captured: 0,
    unchanged: 0,
    discovered: 0,
    failed: 0,
    pages: 1,
    requests: 1,
    bytes: 0,
    ...change,
  };
}
const captureOf = (change: Partial<ScheduleModel>) => ({
  id: 'c',
  type: 'capture',
  modeType: 'interval',
  timeZone: 'Asia/Tashkent',
  isEnabled: true,
  ...change,
});
const subscriptionOf = (id: string, change: object) => ({
  id,
  tenantId: 't1',
  type: 'channel',
  rules: [],
  modeType: 'pull',
  status: 'active',
  context: {},
  createdAtUtc: Since,
  ...change,
});
const overview = {
  contentSourceId: Source,
  key: 'a_uz',
  name: 'A.uz',
  platformInstanceType: 'other',
  url: 'https://a.uz/',
  readMethod: 'page',
  isAvailable: true,
  contentPublisherId: 'pub-1',
  status: 'healthy',
  contentSourceStatus: 'active',
  newPostsDaily: Array.from({ length: 14 }, () => 0),
  sections: [],
  health: { hostKey: 'a.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};
const post = {
  id: 'x1',
  status: 'live',
  revision: 3,
  base: { schema: 'wod.post.v1', title: 'Autumn concert' },
  links: [],
  fieldSources: {},
  firstSeenAtUtc: Since,
  lastUpdatedAtUtc: Since,
};

/** A client over the routes, with a workspace of one source and one pipeline behind them. */
function serve(routes: Record<string, Route>) {
  const calls: Call[] = [];
  const all: Record<string, Route> = {
    'GET /api/tenants': () => ok([{ id: 't1', slug: 'events', name: 'Events', status: 'active', createdAtUtc: Since }]),
    'GET /api/content-sources': () => ok([{ id: Source, name: 'A.uz', status: 'active', isTurnedOn: true }]),
    'GET /api/content-sources/overview': () => ok([overview]),
    'GET /api/content-publishers': () => ok([]),
    'GET /api/pipelines': () => ok([pipelineOf('p1')]),
    'GET /api/pipelines/p1/stages': () => ok([]),
    'GET /api/runs': () => ok([]),
    'GET /api/subscriptions': () => ok([]),
    'GET /api/content-sources/catalog': () => ok([]),
    ...routes,
  };
  const count = (key: string) => calls.filter((call) => call.key === key).length;
  const fetch: typeof globalThis.fetch = async (input, init) => {
    const { pathname, search } = new URL(String(input), 'https://scfd.example.test');
    const key = `${init?.method ?? 'GET'} ${pathname}`;
    calls.push({ key, query: search, ...(typeof init?.body === 'string' ? { body: JSON.parse(init.body) } : {}) });
    return all[key]?.(init, count(key)) ?? failed(404);
  };
  const schedulesSent = () =>
    calls.filter((call) => call.key.startsWith('PUT ')).map((call) => call.body!.schedules as ScheduleModel[]);
  /** The query string of each call of one route, in order. */
  const queries = (key: string) => calls.filter((call) => call.key === key).map((call) => call.query);
  /** Every request's key, in the order they were sent. */
  const sent = () => calls.map((call) => call.key);
  return { client: createScfdClient({ fetch }), count, queries, sent, schedulesSent };
}

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

async function settle() {
  for (let turn = 0; turn < 8; turn++) await flushPromises();
}

/** Opens a session over the API, with a panel in it; the poll stays out of the way. */
async function open(
  { client }: ReturnType<typeof serve>,
  panel?: Component,
  props: Record<string, unknown> = {},
  options: Record<string, unknown> = {},
) {
  let session!: ScfdConsole;
  const Host = defineComponent({
    setup: () => () =>
      h(
        ScfdConsoleProvider,
        {
          client,
          navigation: { href: () => '#', go: vi.fn() },
          isOperator: true,
          refreshIntervalMs: 60_000,
          ...options,
        } as never,
        {
          default: (slot: { session: ScfdConsole }) => {
            session = slot.session;
            return session.connected.value && panel ? h(panel, props) : null;
          },
        },
      ),
  });
  const wrapper = mount(Host, { attachTo: document.body });
  wrappers.push(wrapper);
  await settle();
  return { wrapper, session };
}

/** Presses the first Retry on screen. */
async function retry(wrapper: ReturnType<typeof mount>) {
  await wrapper
    .findAll('button')
    .find((item) => item.text() === 'Retry')!
    .trigger('click');
  await settle();
}

describe('an edit while a refresh is under way', () => {
  /** An API whose second pipelines read answers late, with what was stored when it was asked. */
  function lateRead() {
    let stored = [captureOf({ every: 'PT6H' })];
    let release!: () => void;
    const api = serve({
      'GET /api/pipelines': (_init, n) => {
        const now = ok([pipelineOf('p1', { schedules: stored })]);
        return n === 2 ? new Promise<Response>((resolve) => (release = () => resolve(now))) : now;
      },
      'PUT /api/pipelines/p1': (init) => {
        const { schedules } = JSON.parse(String(init!.body)) as { schedules: ScheduleModel[] };
        stored = schedules.map((row) => ({ ...row, id: row.type }));
        return ok(pipelineOf('p1', { schedules: stored }));
      },
    });
    return { api, release: () => release() };
  }

  it('builds the second edit on the first, not on the read that was already out', async () => {
    const { api, release } = lateRead();
    const { session } = await open(api);
    void session.refresh();
    await settle();

    const first = session.saveSectionSchedule('p1', { everyHours: 1 });
    await settle();
    release();
    expect(await first).toBe(true);
    expect(session.pipelineOf('p1')!.schedules.map((row) => row.every)).toEqual(['PT1H']);

    await session.saveSectionSchedule('p1', { check: 'daily' });
    expect(api.schedulesSent().map((rows) => rows.map((row) => [row.type, row.every]))).toEqual([
      [['capture', 'PT1H']],
      [
        ['capture', 'PT1H'],
        ['check', 'P1D'],
      ],
    ]);
  });

  it('builds the second edit on the first when the read after it fails', async () => {
    let stored = [captureOf({ every: 'PT6H' })];
    const api = serve({
      'GET /api/pipelines': (_init, n) => (n === 1 ? ok([pipelineOf('p1', { schedules: stored })]) : failed()),
      'PUT /api/pipelines/p1': (init) => {
        stored = (JSON.parse(String(init!.body)) as { schedules: typeof stored }).schedules;
        return ok(pipelineOf('p1', { schedules: stored }));
      },
    });
    const { session } = await open(api);
    await session.saveSectionSchedule('p1', { everyHours: 1 });
    await session.saveSectionSchedule('p1', { check: 'daily' });
    expect(api.schedulesSent()[1]!.map((row) => [row.type, row.every])).toEqual([
      ['capture', 'PT1H'],
      ['check', 'P1D'],
    ]);
    expect(session.pipelineState.value).toBe('stale');
  });
});

describe('an action', () => {
  it('ends only once its result is on screen, so the button cannot read as idle again', async () => {
    const runs: object[] = [];
    const api = serve({
      'GET /api/runs': () => ok([...runs]),
      'POST /api/runs': () => {
        runs.push(runOf('r1', { status: 'queued', finishedAtUtc: undefined }));
        return ok(runs[0]);
      },
    });
    const { session } = await open(api);
    void session.refresh();
    expect(await session.startRun('p1')).toBe(true);
    expect(session.runsOf('p1').map((run) => run.id)).toEqual(['r1']);
  });
});

describe('a second edit of a stage', () => {
  it('waits until the first is read back, and keeps it', async () => {
    let stage = { batchSize: 20, isDisabled: false };
    let release: (() => void) | undefined;
    const answer = () =>
      ok([
        {
          type: 'postFollowUpCapture',
          isAvailable: true,
          schedule: { ...captureOf({ every: 'PT1H' }), type: 'postFollowUpCapture', stage },
          options: stage,
          limits: StageLimits.postFollowUpCapture,
          runs: [],
        },
      ]);
    const api = serve({
      'GET /api/pipelines/p1/stages': (_init, n) =>
        n === 1 ? answer() : new Promise<Response>((resolve) => (release = () => resolve(answer()))),
      'PUT /api/pipelines/p1/stages': (init) => {
        stage = (JSON.parse(String(init!.body)) as { stage: typeof stage }).stage;
        return ok(true);
      },
    });
    const source = { ...overview, sections: [{ pipelineId: 'p1', name: 'p1', isPaused: false }] };
    const { wrapper } = await open(api, ContentSourcePipelinesTab, { source });
    const batch = () => wrapper.get<HTMLInputElement>('input[type="number"]');
    await wrapper
      .findAll('button')
      .find((item) => item.text() === 'Disable')!
      .trigger('click');
    await settle();
    expect(stage.isDisabled).toBe(true);
    expect(batch().element.disabled).toBe(true);

    release!();
    await settle();
    await batch().setValue('30');
    await batch()
      .element.closest('form')!
      .dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
    expect(stage).toEqual({ batchSize: 30, isDisabled: true });
  });
});

describe('a schedule written after a stage change', () => {
  /** A pipeline with a follow-up stage the stage card turns off, on a source tab; `read` answers the pipelines. */
  async function openStage(read: (n: number, answer: () => Response) => Response | Promise<Response>) {
    let stage = { batchSize: 20, isDisabled: false };
    const followUp = () => ({ ...captureOf({ every: 'PT1H' }), id: 'f', type: 'postFollowUpCapture', stage });
    const api = serve({
      'GET /api/pipelines': (_init, n) =>
        read(n, () => ok([pipelineOf('p1', { schedules: [captureOf({ every: 'PT6H' }), followUp()] })])),
      'GET /api/pipelines/p1/stages': () =>
        ok([
          {
            type: 'postFollowUpCapture',
            isAvailable: true,
            schedule: followUp(),
            options: stage,
            limits: StageLimits.postFollowUpCapture,
            runs: [],
          },
        ]),
      'PUT /api/pipelines/p1/stages': (init) => {
        stage = (JSON.parse(String(init!.body)) as { stage: typeof stage }).stage;
        return ok(true);
      },
      'PUT /api/pipelines/p1': () => ok(pipelineOf('p1')),
    });
    const source = { ...overview, sections: [{ pipelineId: 'p1', name: 'p1', isPaused: false }] };
    const { wrapper, session } = await open(api, ContentSourcePipelinesTab, { source });
    const turnOff = async () => {
      await wrapper
        .findAll('button')
        .find((item) => item.text() === 'Disable')!
        .trigger('click');
      await settle();
    };
    /** The follow-up stage as the first schedule write sent it back. */
    const sentStage = () =>
      api
        .schedulesSent()
        .filter(Boolean)[0]
        ?.find((row) => row.type === 'postFollowUpCapture')?.stage;
    return { api, session, turnOff, sentStage };
  }

  it('waits until the pool has read the change, and sends it back', async () => {
    let release!: () => void;
    const { session, turnOff, sentStage } = await openStage((n, answer) =>
      n === 2 ? new Promise<Response>((resolve) => (release = () => resolve(answer()))) : answer(),
    );
    await turnOff();
    expect(session.pending.value).toBe(true);
    expect(await session.saveSectionSchedule('p1', { everyHours: 1 })).toBe(false);

    release();
    await settle();
    expect(session.pending.value).toBe(false);
    expect(await session.saveSectionSchedule('p1', { everyHours: 1 })).toBe(true);
    expect(sentStage()).toMatchObject({ isDisabled: true });
  });

  it('writes no schedule back while the pipelines could not be read since the change', async () => {
    let down = false;
    const { api, session, turnOff, sentStage } = await openStage((_n, answer) => (down ? failed() : answer()));
    down = true;
    await turnOff();
    expect(await session.saveSectionSchedule('p1', { everyHours: 1 })).toBe(false);
    expect(await session.setPipelineCollecting('p1', false)).toBe(false);
    expect(await session.savePipelineLimits('p1', { maxPages: 2 })).toBe(false);
    expect(api.count('PUT /api/pipelines/p1')).toBe(0);
    expect(session.failure.value).toContain('could not be read since a stage changed');

    down = false;
    await session.refresh();
    await settle();
    expect(await session.saveSectionSchedule('p1', { everyHours: 1 })).toBe(true);
    expect(sentStage()).toMatchObject({ isDisabled: true });
  });
});

describe('a write that never answers', () => {
  it('ends later than a read would, reads again, and says the result is unknown, not that it failed', async () => {
    const clocks: { ms: number; clock: AbortController }[] = [];
    vi.spyOn(AbortSignal, 'timeout').mockImplementation((ms) => {
      const clock = new AbortController();
      clocks.push({ ms, clock });
      return clock.signal;
    });
    const section = { pipelineId: 'p1', name: 'p1', isCollecting: true, isPaused: false };
    const api = serve({
      'GET /api/content-sources/overview': () => ok([{ ...overview, sections: [section] }]),
      'POST /api/runs': hang,
    });
    const { session } = await open(api);
    const readMs = Math.max(...clocks.map((item) => item.ms));
    const reads = api.count('GET /api/pipelines');
    const onFailure = vi.fn();
    const onUnanswered = vi.fn();
    const started = session.collectNow(Source, { quiet: true, onFailure, onUnanswered });
    await settle();
    expect(session.pending.value).toBe(true);

    const write = clocks.at(-1)!;
    expect(write.ms).toBeGreaterThan(readMs);
    write.clock.abort(new DOMException('Timed out', 'TimeoutError'));
    expect(await started).toBe(false);
    expect(session.pending.value).toBe(false);
    expect(api.count('GET /api/pipelines')).toBe(reads + 1);
    expect(onUnanswered).toHaveBeenCalledOnce();
    expect(onFailure).not.toHaveBeenCalled();
    expect(session.failure.value).toContain('the result is unknown');
  });
});

describe('a write whose answer is lost', () => {
  const section = { pipelineId: 'p1', name: 'p1', isCollecting: true, isPaused: false };

  it.each([
    ['a dropped connection', () => Promise.reject(new TypeError('Failed to fetch'))],
    ['a 502', () => failed(502)],
    ['a 504', () => failed(504)],
  ])('says the result is unknown after %s, not that the write was refused', async (_after, answer) => {
    const api = serve({
      'GET /api/content-sources/overview': () => ok([{ ...overview, sections: [section] }]),
      'POST /api/runs': answer,
    });
    const { session } = await open(api);
    const onFailure = vi.fn();
    const onUnanswered = vi.fn();

    expect(await session.collectNow(Source, { quiet: true, onFailure, onUnanswered })).toBe(false);
    expect(onUnanswered).toHaveBeenCalledOnce();
    expect(onFailure).not.toHaveBeenCalled();
    expect(session.failure.value).toContain('the result is unknown');
  });

  it('reads the stages again after a stage run that got no answer', async () => {
    const stage = {
      type: 'postFollowUpCapture',
      isAvailable: true,
      options: { batchSize: 20 },
      limits: StageLimits.postFollowUpCapture,
      runs: [],
    };
    const api = serve({
      'GET /api/pipelines/p1/stages': () => ok([{ ...stage, pending: 1, failed: 0 }]),
      'POST /api/runs': () => failed(504),
    });
    const { wrapper } = await open(api, ContentSourcePipelinesTab, { source: { ...overview, sections: [section] } });
    const reads = api.count('GET /api/pipelines/p1/stages');

    await wrapper
      .findAll('button')
      .find((item) => item.text() === 'Run now')!
      .trigger('click');
    await settle();

    expect(api.count('POST /api/runs')).toBe(1);
    expect(api.count('GET /api/pipelines/p1/stages')).toBe(reads + 1);
    expect(wrapper.text()).toContain('the result is unknown');
  });

  it('holds Run now until the stages are read once, so one lost answer queues no second run', async () => {
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
    let isDown = false;
    const stage = {
      type: 'postFollowUpCapture',
      isAvailable: true,
      options: { batchSize: 20 },
      limits: StageLimits.postFollowUpCapture,
      runs: [],
    };
    const api = serve({
      'GET /api/pipelines/p1/stages': () => (isDown ? failed(503) : ok([{ ...stage, pending: 1, failed: 0 }])),
      'POST /api/runs': () => failed(502),
    });
    const { wrapper } = await open(api, ContentSourcePipelinesTab, { source: { ...overview, sections: [section] } });
    const runNow = () => wrapper.findAll('button').find((item) => item.text() === 'Run now')!;
    const poll = async () => {
      vi.advanceTimersByTime(PipelinePollMs);
      await settle();
    };

    isDown = true;
    await runNow().trigger('click');
    await settle();
    await poll();
    expect(runNow().attributes('disabled')).toBeDefined();
    await runNow().trigger('click');
    await settle();
    expect(api.count('POST /api/runs')).toBe(1);

    isDown = false;
    await poll();
    expect(runNow().attributes('disabled')).toBeUndefined();
  });

  it.each([
    ['a source’s Pipelines tab', ContentSourcePipelinesTab, { source: { ...overview, sections: [section] } }],
    ['the section’s page', PipelinePanel, { pipelineId: 'p1', tab: 'overview' }],
    ['the stage’s page', PipelinePanel, { pipelineId: 'p1', stage: 'postFollowUpCapture', tab: 'overview' }],
  ])('never offers Run now on %s before the stages read after it lands', async (_place, panel, props) => {
    const stage = {
      type: 'postFollowUpCapture',
      isAvailable: true,
      options: { batchSize: 20 },
      limits: StageLimits.postFollowUpCapture,
      runs: [],
    };
    const stages = () => ok([{ ...stage, pending: 1, failed: 0 }]);
    let release: (() => void) | undefined;
    let isHeld = false;
    const api = serve({
      'GET /api/content-sources/overview': () => ok([{ ...overview, sections: [section] }]),
      'GET /api/pipelines/p1/stages': () =>
        isHeld ? new Promise<Response>((resolve) => (release = () => resolve(stages()))) : stages(),
      'POST /api/runs': () => failed(504),
    });
    const { wrapper } = await open(api, panel, props);
    const runNow = () => wrapper.findAll('button').find((item) => item.text() === 'Run now')!;
    const isOffered = () => runNow().attributes('disabled') === undefined;
    const offers: boolean[] = [];
    const observer = new MutationObserver(() => offers.push(isOffered()));
    observer.observe(document.body, { subtree: true, attributes: true, childList: true });

    isHeld = true;
    await runNow().trigger('click');
    await settle();
    observer.disconnect();
    expect(wrapper.text()).toContain('the result is unknown');
    expect(offers.length).toBeGreaterThan(0);
    expect([...offers, isOffered()]).not.toContain(true);

    release!();
    await settle();
    expect(isOffered()).toBe(true);
  });
});

describe('stages the server refuses', () => {
  it('are asked for once, then only when somebody asks or the tab is seen again', async () => {
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
    let status = 403;
    const api = serve({ 'GET /api/pipelines/p1/stages': () => (status === 200 ? ok([]) : failed(status)) });
    const section = { pipelineId: 'p1', name: 'p1', isCollecting: true, isPaused: false };
    const { wrapper } = await open(api, ContentSourcePipelinesTab, { source: { ...overview, sections: [section] } });
    const asked = () => api.count('GET /api/pipelines/p1/stages');
    const poll = async () => {
      vi.advanceTimersByTime(PipelinePollMs);
      await settle();
    };
    await poll();
    await poll();
    expect(asked()).toBe(1);

    await retry(wrapper);
    await poll();
    expect(asked()).toBe(2);

    document.dispatchEvent(new Event('visibilitychange'));
    await poll();
    await poll();
    expect(asked()).toBe(3);

    // A server that is down may be back at any time, so the timer keeps asking it.
    status = 503;
    await retry(wrapper);
    await poll();
    await poll();
    expect(asked()).toBe(6);
  });
});

describe('a running run the server refuses', () => {
  it('is asked for once, then only when somebody asks or the tab is seen again', async () => {
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
    let status = 200;
    const running = runOf('r1', { status: 'running', finishedAtUtc: undefined });
    const api = serve({
      'GET /api/runs/r1': () => ok(running),
      'GET /api/runs/r1/audit': () => (status === 200 ? ok([]) : failed(status)),
    });
    const { wrapper } = await open(api, RunAuditPanel, { contentSourceId: Source, runId: 'r1' });
    const asked = () => api.count('GET /api/runs/r1/audit');
    const poll = async () => {
      vi.advanceTimersByTime(PipelinePollMs);
      await settle();
    };
    await poll();
    expect(asked()).toBe(2);

    status = 403;
    await poll();
    await poll();
    await poll();
    expect(asked()).toBe(3);

    await retry(wrapper);
    await poll();
    expect(asked()).toBe(4);

    document.dispatchEvent(new Event('visibilitychange'));
    await poll();
    await poll();
    expect(asked()).toBe(5);

    // A server that is down may be back at any time, so the timer keeps asking it.
    status = 503;
    await retry(wrapper);
    await poll();
    expect(asked()).toBe(7);
  });
});

describe('a runs retry', () => {
  it('lands nothing once a newer refresh has started', async () => {
    const runs: object[] = [];
    let release!: () => void;
    const api = serve({
      'GET /api/runs': (_init, n) => {
        const now = ok([...runs]);
        return n === 2 ? new Promise<Response>((resolve) => (release = () => resolve(now))) : now;
      },
      'POST /api/runs': () => {
        runs.push(runOf('r1', { status: 'queued', finishedAtUtc: undefined }));
        return ok(runs[0]);
      },
    });
    const { session } = await open(api);
    const retried = session.retryRuns();
    await settle();
    expect(await session.startRun('p1')).toBe(true);
    release();
    await retried;
    await settle();
    expect(session.runsOf('p1').map((run) => run.id)).toEqual(['r1']);
  });
});

describe('what a page load asks for', () => {
  const Capabilities = `GET /api/content-sources/${Source}/capabilities`;
  const capabilities = () =>
    ok({
      contentSourceId: Source,
      workTypes: ['capture'],
      configuration: { displayName: 'A.uz', readinessType: 'ready', scopeSchema: {} },
    });

  it('is each list once, and no source’s capabilities while no page shows them', async () => {
    const api = serve({ [Capabilities]: capabilities });
    await open(api, HomePanel);
    expect(api.sent().sort()).toEqual([
      'GET /api/content-publishers',
      'GET /api/content-sources',
      'GET /api/content-sources/catalog',
      'GET /api/content-sources/overview',
      'GET /api/pipelines',
      'GET /api/runs',
      'GET /api/subscriptions',
      'GET /api/tenants',
    ]);
  });

  it('names a pipeline’s section from the overview, with its language where two share a name', async () => {
    const sections = [
      { pipelineId: 'p1', name: 'A · Events', label: 'Events', locale: 'ru', isPaused: false },
      { pipelineId: 'p2', name: 'A · Events', label: 'Events', locale: 'uz', isPaused: false },
      { pipelineId: 'p3', name: 'A · Theatre', label: 'Theatre', locale: 'ru', isPaused: false },
      { pipelineId: 'p4', name: 'Archive', isPaused: false },
    ];
    const pipelines = [...['p1', 'p2', 'p3', 'p4'].map((id) => pipelineOf(id)), pipelineOf('p5', { scope: {} })];
    const { session } = await open(
      serve({
        'GET /api/content-sources/overview': () => ok([{ ...overview, sections }]),
        'GET /api/pipelines': () => ok(pipelines),
      }),
    );
    expect(pipelines.map(({ id }) => session.sectionLabel(id))).toEqual([
      'Events · Russian',
      'Events · Uzbek',
      'Theatre',
      'Archive',
      'Whole source',
    ]);
    expect([session.sectionParts('p1'), session.sectionParts('p4')]).toEqual([
      { name: 'Events', locale: 'ru' },
      { name: 'Archive' },
    ]);
  });

  it('is a source’s capabilities once, however many parts of its page show them', async () => {
    const api = serve({ [Capabilities]: capabilities });
    const { session } = await open(api, PostPanel, { contentSourceId: Source, postId: 'x1' });
    expect(api.count(Capabilities)).toBe(1);
    const close = session.openCapabilities(Source);
    await session.refresh();
    close();
    expect(api.count(Capabilities)).toBe(1);
  });

  it('asks no more for capabilities that failed once no page shows them', async () => {
    const api = serve({ [Capabilities]: () => failed(503) });
    const { session } = await open(api);
    const close = session.openCapabilities(Source);
    await settle();
    await session.refresh();
    expect(api.count(Capabilities)).toBe(2);
    close();
    await session.refresh();
    expect(api.count(Capabilities)).toBe(2);
  });

  it('keeps the lists on screen as they are when the answers say the same', async () => {
    const { session } = await open(serve({ 'GET /api/runs': () => ok([runOf('r1')]) }));
    const shown = () => [session.overviews.value, session.pipelines.value, session.runs.value, session.tenants.value];
    const before = shown();
    await session.refresh();
    expect(shown().every((list, index) => list === before[index])).toBe(true);
  });
});

describe('the runs of the pool', () => {
  const ids = (session: ScfdConsole, pipelineId: string) => session.runsOf(pipelineId).map((run) => run.id);

  it('are read in one request per refresh, however many pipelines there are', async () => {
    const pipelines = Array.from({ length: 20 }, (_, index) => pipelineOf(`p${index + 1}`));
    const api = serve({
      'GET /api/pipelines': () => ok(pipelines),
      [`GET /api/content-sources/${Source}/capabilities`]: () =>
        ok({
          contentSourceId: Source,
          workTypes: [],
          configuration: { displayName: 'A.uz', readinessType: 'ready', scopeSchema: {} },
        }),
    });
    const { session } = await open(api);
    const before = api.sent().length;
    await session.refresh();
    expect(api.sent().slice(before).sort()).toEqual([
      'GET /api/content-publishers',
      'GET /api/content-sources',
      'GET /api/content-sources/overview',
      'GET /api/pipelines',
      'GET /api/runs',
      'GET /api/subscriptions',
      'GET /api/tenants',
    ]);
    expect(api.queries('GET /api/runs')).toEqual(['', '']);
  });

  it('group by pipeline, and a pipeline the answer holds none of has no runs', async () => {
    let release!: () => void;
    const answer = ok([
      runOf('new', { pipelineId: 'p1', queuedAtUtc: '2026-12-22T02:00:00Z' }),
      runOf('other', { pipelineId: 'p3', queuedAtUtc: '2026-12-22T01:00:00Z' }),
      runOf('old', { pipelineId: 'p1' }),
    ]);
    const api = serve({
      'GET /api/pipelines': () => ok(['p1', 'p2', 'p3'].map((id) => pipelineOf(id))),
      'GET /api/runs': () => new Promise<Response>((resolve) => (release = () => resolve(answer))),
    });
    const { session } = await open(api);
    expect(session.runsState.value).toBe('loading');
    release();
    await settle();
    expect(session.runsState.value).toBe('ready');
    expect([ids(session, 'p1'), ids(session, 'p2'), ids(session, 'p3')]).toEqual([['new', 'old'], [], ['other']]);
    expect(session.runs.value.map((run) => run.id)).toEqual(['new', 'other', 'old']);
  });

  it('do not wait for the pipelines list', async () => {
    const api = serve({ 'GET /api/pipelines': (init) => hang(init), 'GET /api/runs': () => ok([runOf('r1')]) });
    const { session } = await open(api);
    expect(api.count('GET /api/runs')).toBe(1);
    expect(ids(session, 'p1')).toEqual(['r1']);
  });

  it('keep every pipeline’s last good rows after a failed read', async () => {
    let answer = () => failed();
    const api = serve({
      'GET /api/pipelines': () => ok([pipelineOf('p1'), pipelineOf('p2')]),
      'GET /api/runs': () => answer(),
    });
    const { session } = await open(api);
    expect(session.runsState.value).toBe('unavailable');
    answer = () => ok([runOf('r1'), runOf('r2', { pipelineId: 'p2' })]);
    await session.refresh();
    answer = () => failed();
    await session.refresh();
    expect(session.runsState.value).toBe('stale');
    expect([ids(session, 'p1'), ids(session, 'p2')]).toEqual([['r1'], ['r2']]);
  });

  it('are all read again on a retry, a failed one keeping the last good rows', async () => {
    let answer = () => ok([runOf('r1'), runOf('r2', { pipelineId: 'p2' })]);
    const api = serve({
      'GET /api/pipelines': () => ok([pipelineOf('p1'), pipelineOf('p2')]),
      'GET /api/runs': () => answer(),
    });
    const { session } = await open(api);
    answer = () => failed();
    await session.refresh();

    answer = () => ok([runOf('r3'), runOf('r4', { pipelineId: 'p2' })]);
    await session.retryRuns();
    expect(api.queries('GET /api/runs').at(-1)).toBe('');
    expect(session.runsState.value).toBe('ready');
    expect([ids(session, 'p1'), ids(session, 'p2')]).toEqual([['r3'], ['r4']]);

    answer = () => failed();
    await session.retryRuns();
    expect(session.runsState.value).toBe('stale');
    expect([ids(session, 'p1'), ids(session, 'p2')]).toEqual([['r3'], ['r4']]);

    answer = () => ok([]);
    await session.refresh();
    expect(session.runsState.value).toBe('ready');
    expect(session.runs.value).toEqual([]);
  });
});

describe('subscriptions without a section', () => {
  it('reach the Subscribers page and the Home count', async () => {
    const routes = {
      'GET /api/subscriptions': () =>
        ok([
          subscriptionOf('s1', { type: 'tag', rules: ['music'] }),
          subscriptionOf('s2', { type: 'selector', name: 'Autumn fairs' }),
          subscriptionOf('s3', { pipelineId: 'gone' }),
        ]),
    };
    const { wrapper } = await open(serve(routes), SubscribersPanel);
    const rows = wrapper.findAll('[aria-label="Subscriptions"] > li').map((row) => row.get('p').text());
    expect(rows).toEqual(['Tag · music', 'Selector · Autumn fairs', 'A source no longer in this workspace']);

    const home = await open(serve(routes), HomePanel);
    expect(home.wrapper.get('[aria-label="Health"]').text()).toContain('Active subscriptions3');
  });
});

describe('the Register form', () => {
  it.each([
    ['shows to a session known to hold tenants:manage', ['tenants:manage'], true],
    ['stays away from a session known not to hold it', ['posts:read'], false],
    ['stays away while nobody told the session’s permissions', undefined, false],
  ] as const)('%s', async (_who, permissions, isShown) => {
    const { wrapper } = await open(serve({}), SubscribersPanel, {}, { permissions });
    expect(wrapper.find('form[aria-label="Register a subscriber"]').exists()).toBe(isShown);
  });
});

describe('a failed pipelines read', () => {
  it.each([
    ['Pipelines', PipelinesPanel, {}, 'This workspace has no registered pipelines.'],
    ['a pipeline page', PipelinePanel, { pipelineId: 'p1' }, 'was not found'],
    ['Home', HomePanel, {}, 'No collections yet'],
    ['Subscribers', SubscribersPanel, {}, 'no longer in this workspace'],
  ] as const)('is said on %s, with a Retry, never as none', async (_page, panel, props, wrongWords) => {
    let down = true;
    const api = serve({
      'GET /api/pipelines': () => (down ? failed() : ok([pipelineOf('p1')])),
      'GET /api/subscriptions': () => ok([subscriptionOf('s1', { pipelineId: 'p1' })]),
    });
    const { wrapper } = await open(api, panel, props);
    expect(wrapper.text()).not.toContain(wrongWords);
    expect(wrapper.text()).toContain('could not be loaded.');

    down = false;
    await retry(wrapper);
    expect(wrapper.text()).not.toContain('could not be loaded.');
  });
});

describe('a failed list of who and by whom', () => {
  it('says the subscribers could not be read, never that there are none', async () => {
    const { wrapper } = await open(serve({ 'GET /api/tenants': () => failed() }), SubscribersPanel);
    expect(wrapper.text()).not.toContain('No subscribers yet.');
    expect(wrapper.text()).toContain('The subscribers could not be loaded.');
  });

  it('says a section’s subscribers could not be read when its subscriptions could not', async () => {
    const { wrapper } = await open(serve({ 'GET /api/subscriptions': () => failed() }), SubscribersPanel, {
      section: 'p1',
    });
    expect(wrapper.text()).not.toContain('No subscribers follow this section.');
    expect(wrapper.text()).toContain('The subscribers could not be loaded.');
  });

  it('keeps the sources without filing them under Other when the publishers could not be read', async () => {
    const { wrapper } = await open(serve({ 'GET /api/content-publishers': () => failed() }), ContentSourcesGallery);
    expect(wrapper.text()).not.toContain('Other');
    expect(wrapper.text()).toContain('The publishers could not be loaded.');
    expect(wrapper.text()).toContain('A.uz');
    expect(wrapper.text()).toContain('All sources');
  });
});

describe('a read that never answers', () => {
  /** Stands in for the clock of every read, so a test ends them all at once. */
  function readClock() {
    const clocks: AbortController[] = [];
    vi.spyOn(AbortSignal, 'timeout').mockImplementation(() => {
      const clock = new AbortController();
      clocks.push(clock);
      return clock.signal;
    });
    return async () => {
      for (const clock of clocks.splice(0)) clock.abort(new DOMException('Timed out', 'TimeoutError'));
      await settle();
    };
  }

  it('ends the catalog read, and Retry asks again', async () => {
    const timeOut = readClock();
    const key = 'GET /api/content-sources/catalog';
    const api = serve({ [key]: (init, n) => (n === 1 ? hang(init) : ok([])) });
    const { wrapper, session } = await open(api, AvailableContentSources);
    expect(session.catalogState.value).toBe('loading');
    await timeOut();
    expect(session.catalogState.value).toBe('unavailable');
    expect(wrapper.text()).toContain('The available sources could not be loaded.');
    await retry(wrapper);
    expect(api.count(key)).toBe(2);
    expect(session.catalogState.value).toBe('ready');
  });

  it('ends a source’s runs read on its Runs tab', async () => {
    const timeOut = readClock();
    const key = `GET /api/content-sources/${Source}/runs`;
    const api = serve({ [key]: hang });
    const { wrapper } = await open(api, ContentSourceRunsTab, { source: overview });
    expect(api.count(key)).toBe(1);
    await timeOut();
    expect(wrapper.text()).toContain('Could not load runs');
  });

  it('lets the refresh button on Available ask again while the first read hangs', async () => {
    const key = 'GET /api/content-sources/catalog';
    const api = serve({ [key]: (init, n) => (n === 1 ? hang(init) : ok([])) });
    const { wrapper, session } = await open(api, AvailableContentSources);
    await wrapper.get('button[aria-label="Refresh available sources"]').trigger('click');
    await settle();
    expect(api.count(key)).toBe(2);
    expect(session.catalogState.value).toBe('ready');
  });

  it('ends a source’s capabilities read, and the next refresh asks again', async () => {
    const timeOut = readClock();
    const key = `GET /api/content-sources/${Source}/capabilities`;
    const api = serve({ [key]: (init, n) => (n === 1 ? hang(init) : ok({ contentSourceId: Source, workTypes: [] })) });
    const { session } = await open(api);
    session.openCapabilities(Source);
    await settle();
    expect(session.capabilityErrors.value[Source]).toBeUndefined();
    await timeOut();
    expect(session.capabilityErrors.value[Source]).toBeTruthy();
    await session.refresh();
    await settle();
    expect(api.count(key)).toBe(2);
  });
});

describe('switching a section off and on', () => {
  it.each([
    ['a calendar', captureOf({ modeType: 'cron', cron: '0 9 * * *' })],
    ['an adaptive interval', captureOf({ modeType: 'adaptive', every: 'PT1H', maxEvery: 'PT12H' })],
  ])('changes only whether %s is on', async (_name, capture) => {
    let stored: object = capture;
    const api = serve({
      'GET /api/pipelines': () => ok([pipelineOf('p1', { schedules: [stored] })]),
      'PUT /api/pipelines/p1': (init) => {
        [stored] = (JSON.parse(String(init!.body)) as { schedules: [object] }).schedules;
        return ok(pipelineOf('p1', { schedules: [stored] }));
      },
    });
    const { session } = await open(api);
    await session.setPipelineCollecting('p1', false);
    await session.setPipelineCollecting('p1', true);
    const kept: Partial<ScheduleModel> = { ...(capture as ScheduleModel) };
    delete (kept as { id?: string }).id;
    expect(api.schedulesSent()).toEqual([[{ ...kept, isEnabled: false }], [{ ...kept, isEnabled: true }]]);
  });

  it('drops the calendar when a new interval replaces it, since the service refuses both', async () => {
    const api = serve({
      'GET /api/pipelines': () =>
        ok([pipelineOf('p1', { schedules: [captureOf({ modeType: 'cron', cron: '0 9 * * *' })] })]),
      'PUT /api/pipelines/p1': () => ok(pipelineOf('p1')),
    });
    const { session } = await open(api);
    await session.saveSectionSchedule('p1', { everyHours: 6 });
    const [[row]] = api.schedulesSent() as [[ScheduleModel]];
    expect(row).toMatchObject({ modeType: 'interval', every: 'PT6H' });
    expect(row).not.toHaveProperty('cron');
  });
});

describe('stopping a source', () => {
  it('cancels a paused run too', async () => {
    const api = serve({
      'GET /api/runs': () => ok([runOf('r1', { status: 'paused', finishedAtUtc: undefined }), runOf('r2')]),
      'POST /api/runs/r1/cancel': () => ok(runOf('r1', { status: 'cancelled' })),
    });
    const { session } = await open(api);
    await session.stopContentSourceRuns(Source);
    expect(api.count('POST /api/runs/r1/cancel')).toBe(1);
    expect(api.count('POST /api/runs/r2/cancel')).toBe(0);
  });
});

describe('a page whose read fails once', () => {
  it('says a post’s revisions could not be read, never that none were kept', async () => {
    const api = serve({
      'GET /api/posts/x1': () => ok(post),
      'GET /api/posts/x1/revisions': (_init, n) =>
        n === 1 ? failed() : ok([{ revision: 3, at: Since, updatedFields: ['title'] }]),
    });
    const { wrapper } = await open(api, PostPanel, { contentSourceId: Source, postId: 'x1' });
    const revisions = () => wrapper.get('[aria-label="Revisions"]').text();
    expect(revisions()).not.toContain('before revisions were kept');
    expect(revisions()).toContain('The revisions could not be loaded.');
    await retry(wrapper);
    expect(revisions()).not.toContain('could not be loaded');
  });

  it('says a post’s capture processors could not be read, instead of leaving the section out', async () => {
    const api = serve({ 'GET /api/posts/x1/processing': (_init, n) => (n === 1 ? failed() : ok([])) });
    const { wrapper } = await open(api, ProcessingPasses, { contentSourceId: Source, postId: 'x1', passes: [] });
    expect(wrapper.text()).toContain('The capture processors could not be loaded.');
    await retry(wrapper);
    expect(wrapper.text()).toBe('');
  });

  it('opens the run audit on Retry', async () => {
    const api = serve({
      'GET /api/runs/r1': (_init, n) => (n === 1 ? failed(503) : ok(runOf('r1'))),
      'GET /api/runs/r1/audit': () => ok([]),
      'GET /api/runs/r1/steps': () => ok([]),
    });
    const { wrapper } = await open(api, RunAuditPanel, { contentSourceId: Source, runId: 'r1' });
    expect(wrapper.text()).toContain('could not be loaded.');
    await retry(wrapper);
    expect(api.count('GET /api/runs/r1')).toBe(2);
    expect(wrapper.text()).not.toContain('could not be loaded.');
    expect(wrapper.text()).toContain('completed');
  });

  it('opens the post on Retry', async () => {
    const api = serve({
      'GET /api/posts/x1': (_init, n) => (n === 1 ? failed(503) : ok(post)),
      'GET /api/posts/x1/revisions': () => ok([]),
    });
    const { wrapper } = await open(api, PostPanel, { contentSourceId: Source, postId: 'x1' });
    await retry(wrapper);
    expect(wrapper.get('h1').text()).toBe('Autumn concert');
  });

  it('lists the discoveries on Retry', async () => {
    const key = 'GET /api/pipelines/p1/discoveries';
    const api = serve({ [key]: (_init, n) => (n === 1 ? failed(503) : ok({ data: [], next: '', hasMore: false })) });
    const { wrapper } = await open(api, PipelineDiscoveries, { contentSourceId: Source, pipelineId: 'p1' });
    expect(wrapper.text()).toContain('could not be loaded.');
    await retry(wrapper);
    expect(api.count(key)).toBe(2);
    expect(wrapper.text()).not.toContain('could not be loaded.');
  });
});

describe('an action the session is no longer allowed', () => {
  const refused = () => serve({ 'POST /api/runs': () => failed(401) });

  it('says so once for an API key, which has no sign-in message of its own', async () => {
    const feedback = createFeedbackBus();
    const notify = vi.spyOn(feedback, 'notify');
    const { session } = await open(refused(), undefined, {}, { feedback });
    expect(await session.startRun('p1')).toBe(false);
    expect(notify).toHaveBeenCalledTimes(1);
    expect(JSON.stringify(notify.mock.calls[0])).toContain('Sign in or reconnect to continue.');
  });

  it('leaves it to the sign-in screen when the host manages the connection', async () => {
    const feedback = createFeedbackBus();
    const notify = vi.spyOn(feedback, 'notify');
    const { session } = await open(refused(), undefined, {}, { feedback, connectionManaged: true });
    expect(await session.startRun('p1')).toBe(false);
    expect(notify).not.toHaveBeenCalled();
  });
});
