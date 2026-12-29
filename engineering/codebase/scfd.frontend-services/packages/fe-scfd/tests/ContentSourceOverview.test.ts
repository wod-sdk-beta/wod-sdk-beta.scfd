import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { nextTick, ref, shallowRef, type ShallowRef } from 'vue';
import { moveConsoleClock } from '../src/admin/scfdConsole/ConsoleClock';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import ContentSourceOverviewTab from '../src/admin/scfdConsole/ContentSourceOverviewTab.vue';
import { attentionGroups } from '../src/admin/scfdConsole/ContentSourceSummary';
import { attentionFact } from '../src/admin/scfdConsole/OverviewWords';
import { distinctReasonWords } from '../src/admin/scfdConsole/RunWords';
import type {
  ContentSourceAttentionModel,
  ContentSourcePostFollowUpCaptureModel,
  ContentSourceOverviewModel,
  ContentSourceStageSummaryModel,
  ContentSourceSummaryModel,
  ContentSourceSummarySectionModel,
} from '../src/contracts';
import { createScfdClient } from '../src/kit';
import { FetchOutcomeType, RunReasonType } from '../src/contracts';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const now = new Date('2026-11-28T12:00:00Z');
const wrappers: VueWrapper[] = [];

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(now);
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.useRealTimers();
});

/** A run of a stage, `minutesAgo` before the pinned clock. */
function runOf(status: string, minutesAgo: number, reason?: RunReasonType): ContentSourcePostFollowUpCaptureModel {
  return {
    runId: `run-${status}-${minutesAgo}`,
    pipelineId: 'concerts',
    triggerType: 'schedule',
    at: new Date(now.getTime() - minutesAgo * 60_000).toISOString(),
    status: status as ContentSourcePostFollowUpCaptureModel['status'],
    ...(reason ? { reasonType: reason } : {}),
    newPosts: 4,
    found: 23,
  };
}

const quiet = (kind: ContentSourceStageSummaryModel['type']): ContentSourceStageSummaryModel => ({
  type: kind,
  modeType: 'onDemand',
  isOverdue: false,
});

/** A section with the given stages; the rest are on demand and have not run. */
function sectionOf(pipelineId: string, ...stages: ContentSourceStageSummaryModel[]): ContentSourceSummarySectionModel {
  return {
    pipelineId,
    name: pipelineId,
    subscribers: 0,
    stages: (['postPreviewCapture', 'postFollowUpCapture', 'postContentProcessing'] as const).map(
      (kind) => stages.find((stage) => stage.type === kind) ?? quiet(kind),
    ),
  };
}

const labels: Readonly<Record<string, string>> = { concerts: 'Concerts', theatre: 'Theatre', expo: 'Expo' };
const sectionLabel = (id: string) => labels[id] ?? id;

describe('attention', () => {
  const attention: ContentSourceAttentionModel[] = [
    { type: 'backlog', severityLevel: 'warning', pipelineId: 'concerts', stageType: 'postFollowUpCapture', count: 12 },
    {
      type: 'stageFailed',
      severityLevel: 'danger',
      pipelineId: 'concerts',
      stageType: 'postPreviewCapture',
      at: runOf('failed', 35).at,
      reasonType: FetchOutcomeType.RateLimited,
    },
    { type: 'hostPaused', severityLevel: 'warning', reasonType: FetchOutcomeType.RateLimited },
    { type: 'consecutiveFailures', severityLevel: 'danger', count: 3 },
    { type: 'runsNeedAttention', severityLevel: 'warning', count: 1, at: runOf('failed', 35).at },
    {
      type: 'backlog',
      severityLevel: 'warning',
      pipelineId: 'expo',
      stageType: 'postFollowUpCapture',
      count: 4,
      at: runOf('failed', 5).at,
    },
    {
      type: 'stageFailed',
      severityLevel: 'danger',
      pipelineId: 'theatre',
      stageType: 'postContentProcessing',
      at: runOf('failed', 10).at,
    },
  ];
  const summary: ContentSourceSummaryModel = {
    contentSourceId: 'anons',
    sections: [
      sectionOf(
        'concerts',
        {
          type: 'postPreviewCapture',
          modeType: 'scheduled',
          every: 'PT15M',
          isOverdue: false,
          lastRun: runOf('failed', 35, RunReasonType.SourceOutcome),
        },
        {
          ...quiet('postFollowUpCapture'),
          pending: 12,
        },
      ),
      { ...sectionOf('theatre', { ...quiet('postContentProcessing'), lastRun: runOf('failed', 10) }), name: 'Theatre' },
      { ...sectionOf('expo', { ...quiet('postFollowUpCapture'), pending: 4 }), name: 'Expo' },
    ],
    attention,
    days: [],
  };

  it('leads with the source-wide rows, then one group per section, worst and newest first, its name said once', () => {
    const groups = attentionGroups(summary, { workerOff: true, sectionLabel });
    expect(groups.map((group) => group.label)).toEqual([undefined, 'Theatre', 'Concerts', 'Expo']);
    expect(groups.map((group) => group.rows.map((row) => row.fact))).toEqual([
      [
        '3 failures in a row',
        'The SCFD worker is off on this server · queued runs wait',
        '1 run needs attention',
        'Reading is paused · rate limited',
      ],
      ['Post Content Processing failed'],
      ['Post Preview Capture failed · rate limited', 'Post FollowUp Capture backlog · 12 queued'],
      ['Post FollowUp Capture backlog · 4 queued'],
    ]);
    expect(groups.flatMap((group) => group.rows.map((row) => row.tab))).toEqual([
      'runs',
      'runs',
      'runs',
      'settings',
      'pipelines',
      'pipelines',
      'pipelines',
      'pipelines',
    ]);
    expect(groups[2]!.pipelineId).toBe('concerts');
    expect(groups[2]!.rows.every((row) => row.pipelineId === 'concerts')).toBe(true);
    const quietWorker = attentionGroups(summary, { workerOff: false, sectionLabel });
    expect(quietWorker.flatMap((group) => group.rows).some((row) => row.kind === 'workerOff')).toBe(false);
  });

  it('keeps a source-wide kind out of a section group even when the server names a section', () => {
    const named: ContentSourceSummaryModel = {
      ...summary,
      attention: [
        {
          type: 'refusal',
          severityLevel: 'danger',
          pipelineId: 'concerts',
          at: runOf('failed', 1).at,
          reasonType: FetchOutcomeType.Challenge,
        },
        {
          type: 'backlog',
          severityLevel: 'warning',
          pipelineId: 'concerts',
          stageType: 'postFollowUpCapture',
          count: 12,
        },
      ],
    };
    const groups = attentionGroups(named, { workerOff: false, sectionLabel });
    expect(groups.map((group) => [group.label, group.rows.map((row) => row.kind)])).toEqual([
      [undefined, ['refusal']],
      ['Concerts', ['backlog']],
    ]);
  });

  it('splits a backlog into queued and failed items, and leaves the failed part out at none', () => {
    const backlogOf = (failed: number): ContentSourceSummaryModel => ({
      contentSourceId: 'anons',
      sections: [sectionOf('concerts', { ...quiet('postFollowUpCapture'), pending: 240, failed })],
      attention: [
        {
          type: 'backlog',
          severityLevel: 'warning',
          pipelineId: 'concerts',
          stageType: 'postFollowUpCapture',
          count: 265,
        },
      ],
      days: [],
    });
    const factOf = (summaryOf: ContentSourceSummaryModel) =>
      attentionGroups(summaryOf, { workerOff: false, sectionLabel }).flatMap((group) => group.rows)[0]!.fact;
    expect(factOf(backlogOf(25))).toBe('Post FollowUp Capture backlog · 240 queued · 25 failed');
    expect(factOf(backlogOf(0))).toBe('Post FollowUp Capture backlog · 240 queued');
  });

  it('says one muted line when nothing needs the operator, and the worker row instead when the worker is off', async () => {
    const healthy = await mountOverview({ contentSourceId: 'anons', sections: [], attention: [], days: [] });
    const panel = healthy.get('[aria-label="Attention"]');
    expect(panel.get('[data-attention-healthy]').text()).toBe('Nothing needs attention');
    expect(panel.findAll('p').map((line) => line.text())).toEqual(['Nothing needs attention']);
    expect(panel.find('[data-attention]').exists()).toBe(false);

    const workerOff = await mountOverview({ contentSourceId: 'anons', sections: [], attention: [], days: [] }, false);
    const rows = workerOff.get('[aria-label="Attention"]');
    expect(rows.find('[data-attention-healthy]').exists()).toBe(false);
    expect(rows.get('[data-attention="workerOff"]').text()).toContain('The SCFD worker is off');
  });

  it('moves the age of an attention row with the console’s clock', async () => {
    const at = new Date(now.getTime() - 3_600_000).toISOString();
    const wrapper = await mountOverview({
      contentSourceId: 'anons',
      sections: [],
      attention: [{ type: 'refusal', severityLevel: 'warning', at }],
      days: [],
    });
    const row = () => wrapper.get('[data-attention="refusal"]').text();
    expect(row()).toContain('1 h');
    vi.setSystemTime(new Date(now.getTime() + 3_600_000));
    moveConsoleClock();
    await nextTick();
    expect(row()).toContain('2 h');
  });

  it('says why a source this host has not loaded is not available, in place of its attention rows', async () => {
    const wrapper = await mountOverview({ contentSourceId: 'anons', sections: [], attention: [], days: [] }, false);
    await wrapper.setProps({ source: { ...source, isAvailable: false } });
    const panel = wrapper.get('[aria-label="Attention"]');
    expect(panel.get('[data-attention-unavailable]').text()).toContain('Not available');
    expect(panel.get('[data-attention-unavailable]').text()).toContain('Collected posts stay readable.');
    expect(panel.find('[data-attention]').exists()).toBe(false);
    expect(panel.find('[data-attention-healthy]').exists()).toBe(false);
  });

  it('draws each row with its severity glyph, age and the tab that owns it, and opens Pipelines on the section', async () => {
    const wrapper = await mountOverview(summary);
    const panel = wrapper.get('[aria-label="Attention"]');
    expect(panel.findAll('[data-attention-group]').map((group) => group.attributes('data-attention-group'))).toEqual([
      'source',
      'theatre',
      'concerts',
      'expo',
    ]);
    expect(panel.find('[data-attention-group="source"] [data-attention-heading]').exists()).toBe(false);
    const headings = panel.findAll('h3[data-attention-heading]');
    expect(headings.map((heading) => heading.text())).toEqual(['Theatre', 'Concerts', 'Expo']);
    const concerts = panel.get('[data-attention-group="concerts"]');
    expect(concerts.get('ul').attributes('aria-label')).toBe('Concerts');
    expect(concerts.text().match(/Concerts/g)).toHaveLength(1);
    const rows = panel.findAll('[data-attention]');
    expect(rows.map((row) => row.attributes('data-severity'))).toEqual([
      'danger',
      'warning',
      'warning',
      'danger',
      'danger',
      'warning',
      'warning',
    ]);
    const failed = concerts.get('[data-attention="stageFailed"]');
    expect(failed.get('svg[role="img"]').attributes('aria-label')).toBe('Problem');
    expect(failed.text()).toContain('Post Preview Capture failed · rate limited');
    expect(failed.text()).toContain('35 min');
    const link = failed.get('a');
    expect(link.attributes('href')).toBe('/sources/anons/pipelines');
    await link.trigger('click');
    expect(session.focusedPipelineId.value).toBe('concerts');
    expect(session.navigation.value?.go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'pipelines' });
    expect(panel.get('[data-attention="hostPaused"] a').attributes('href')).toBe('/sources/anons/settings');
  });
});

describe('layout', () => {
  it('puts Attention first, then Categories and Activity together in the main column', async () => {
    // `ConsoleLooks.browser.ts` measures the two columns and the stacked order.
    const wrapper = await mountOverview({ contentSourceId: 'anons', sections: [], attention: [], days: [] });
    const row = wrapper.get('[data-overview-row]');
    const [side, main] = Array.from(row.element.children);
    expect(side!.tagName).toBe('ASIDE');
    expect(side!.getAttribute('data-overview-panel')).toBe('attention');
    expect(Array.from(main!.children).map((panel) => panel.getAttribute('data-overview-panel'))).toEqual([
      'categories',
      'activity',
    ]);
    // Attention carries a visible heading, as its two siblings do.
    expect(wrapper.get('[aria-label="Attention"] h2').text()).toBe('Attention');
    expect(row.get('[data-overview-panel="categories"] h2').text()).toBe('Categories');
    expect(wrapper.findAll('[data-overview-panel]').map((panel) => panel.attributes('data-overview-panel'))).toEqual([
      'attention',
      'categories',
      'activity',
    ]);
  });

  it('follows an attention row through its own link, with no click handler around it', async () => {
    const wrapper = await mountOverview({
      contentSourceId: 'anons',
      sections: [sectionOf('concerts')],
      attention: [
        {
          type: 'backlog',
          severityLevel: 'warning',
          pipelineId: 'concerts',
          stageType: 'postFollowUpCapture',
          count: 2,
        },
      ],
      days: [],
    });
    const link = wrapper.get('[data-attention="backlog"] a');
    expect(link.element.parentElement!.tagName).not.toBe('SPAN');
    (link.element as HTMLAnchorElement).click();
    expect(session.focusedPipelineId.value).toBe('concerts');
    expect(session.navigation.value?.go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'pipelines' });
  });

  it('turns a category on through the session from its tile', async () => {
    const wrapper = await mountOverview({ contentSourceId: 'anons', sections: [], attention: [], days: [] });
    const theatre = wrapper.get('[data-overview-panel="categories"] [data-tile="https://anons.uz/theatre"]');
    expect(theatre.attributes('aria-pressed')).toBe('false');
    await theatre.trigger('click');
    expect(session.setSectionCollecting).toHaveBeenCalledWith('anons', listed[1], true);
  });
});

describe('reasons', () => {
  it('shows a reason only when it says more than the status', () => {
    expect(distinctReasonWords('cancelled', 'cancelled')).toBeUndefined();
    expect(distinctReasonWords('partial', RunReasonType.PageLimit)).toBe('page limit');
    expect(distinctReasonWords('completed', 'exhausted')).toBeUndefined();
    expect(distinctReasonWords('failed', RunReasonType.TimeLimit)).toBe('time limit');
    expect(
      attentionFact(
        {
          type: 'stageFailed',
          severityLevel: 'danger',
          pipelineId: 'concerts',
          stageType: 'postContentProcessing',
          reasonType: FetchOutcomeType.FetchTimeout,
        },
        { stage: 'Post Content Processing' },
      ),
    ).toBe('Post Content Processing failed · timed out');
  });
});

describe('the summary read', () => {
  it('offers a Retry on the activity grid when the read fails', async () => {
    const wrapper = await mountOverview({ contentSourceId: 'anons', sections: [], attention: [], days: [] });
    const failing = vi.fn(async () =>
      ResultExtensions.fail(ApiFailureFactory.create('http', new Response(null, { status: 500 }))),
    );
    (session.client as ShallowRef<unknown>).value = { pipelineStages: {}, getContentSourceSummary: failing };
    await flushPromises();
    const activity = () => wrapper.get('[data-overview-panel="activity"]');
    expect(activity().get('[data-activity-failed]').text()).toContain('The activity could not be loaded.');
    expect(failing).toHaveBeenCalledTimes(1);
    await activity().get('[data-activity-failed] button').trigger('click');
    await flushPromises();
    expect(failing).toHaveBeenCalledTimes(2);
  });

  it('reads the summary again when a section’s last run changes', async () => {
    const wrapper = await mountOverview({ contentSourceId: 'anons', sections: [], attention: [], days: [] });
    const read = session.client.value!.getContentSourceSummary as ReturnType<typeof vi.fn>;
    expect(read).toHaveBeenCalledTimes(1);
    await wrapper.setProps({ source: { ...source, newPostsDaily: [1] } });
    await flushPromises();
    expect(read).toHaveBeenCalledTimes(1);
    await wrapper.setProps({
      source: {
        ...source,
        sections: [{ ...section, lastRun: { ...runOf('completed', 1), type: 'postPreviewCapture' } }],
      },
    });
    await flushPromises();
    expect(read).toHaveBeenCalledTimes(2);
  });

  it('reads the summary again when the source’s pause ends, so no row still says it is paused', async () => {
    const paused = { ...source, health: { ...source.health, pausedUntil: '2026-11-27T09:00:00Z' } };
    const wrapper = await mountOverview({ contentSourceId: 'anons', sections: [], attention: [], days: [] });
    await wrapper.setProps({ source: paused });
    await flushPromises();
    const read = session.client.value!.getContentSourceSummary as ReturnType<typeof vi.fn>;
    const { length } = read.mock.calls;
    await wrapper.setProps({ source });
    await flushPromises();
    expect(read).toHaveBeenCalledTimes(length + 1);
  });

  it('reads the summary route and refuses a malformed body', async () => {
    const body: ContentSourceSummaryModel = {
      contentSourceId: 's',
      sections: [sectionOf('a')],
      attention: [],
      days: [],
    };
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: body }));
    const api = createScfdClient({ fetch });
    const result = await api.getContentSourceSummary!('source 1');
    expect(result.ok && result.value).toEqual(body);
    expect(new URL(String(fetch.mock.calls[0]![0]), 'https://console.example/').pathname).toBe(
      '/api/content-sources/source%201/summary',
    );
    for (const broken of [
      [],
      { ...body, sections: undefined },
      {
        ...body,
        sections: [{ ...sectionOf('a'), stages: [{ type: 'capture', modeType: 'onDemand', isOverdue: false }] }],
      },
      { ...body, attention: [{ type: 'backlog', severityLevel: 'info' }] },
    ]) {
      const client = createScfdClient({ fetch: vi.fn(async () => Response.json({ data: broken })) });
      expect((await client.getContentSourceSummary!('s')).ok).toBe(false);
    }
  });
});

const section = {
  pipelineId: 'concerts',
  name: 'Anons · Concerts',
  isCollecting: false,
  isPaused: false,
  posts: 0,
  subscribers: 0,
} satisfies ContentSourceOverviewModel['sections'][number];

const source: ContentSourceOverviewModel = {
  contentSourceId: 'anons',
  isAvailable: true,
  name: 'Anons.uz',
  key: 'anons_uz',
  platformInstanceType: 'other',
  url: 'https://anons.uz/',
  readMethod: 'page',
  status: 'needsAttention',
  contentSourceStatus: 'active',
  newPostsDaily: [],
  sections: [section],
  health: { hostKey: 'anons.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};

/** The sections the source's reader lists, for the Categories panel; none has a pipeline yet. */
const listed = [
  { url: 'https://anons.uz/concerts', label: 'Concerts' },
  { url: 'https://anons.uz/theatre', label: 'Theatre' },
];

/** Mounts the Overview over a session whose client answers `summary`; `worker` is the session's worker flag. */
async function mountOverview(summary: ContentSourceSummaryModel, worker?: boolean) {
  session = {
    client: shallowRef({
      pipelineStages: {},
      getContentSourceSummary: vi.fn(async () => ResultExtensions.ok(summary)),
    }),
    localWorkerEnabled: ref(worker),
    canOperate: ref(true),
    can: () => true,
    focusedPipelineId: ref(''),
    pipelineOf: () => undefined,
    sectionLabel,
    pending: ref(false),
    pipelines: shallowRef([]),
    pipelineState: ref('ready'),
    sectionsOf: () => listed,
    capabilities: shallowRef({ anons: { workTypes: ['capture'] } }),
    capabilityErrors: shallowRef({}),
    openCapabilities: () => () => undefined,
    canCapture: () => true,
    contentSourceOf: () => undefined,
    setSectionCollecting: vi.fn(async () => true),
    setPipelineCollecting: vi.fn(async () => true),
    navigation: ref({
      href: (place: { kind: string; id?: string; tab?: string }) => `/sources/${place.id}/${place.tab ?? ''}`,
      go: vi.fn(),
    }),
  } as unknown as ScfdConsole;
  const wrapper = mount(ContentSourceOverviewTab, { props: { source }, attachTo: document.body });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}
