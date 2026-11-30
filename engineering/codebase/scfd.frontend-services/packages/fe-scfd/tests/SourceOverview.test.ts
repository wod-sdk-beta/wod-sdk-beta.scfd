import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wow-two-beta/fe/foundation/results';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import SourceOverviewTab from '../src/admin/scfdConsole/SourceOverviewTab.vue';
import { attentionGroups } from '../src/admin/scfdConsole/SourceSummary';
import { attentionFact, distinctReasonWords } from '../src/admin/scfdConsole/SourceWords';
import type {
  SourceAttentionModel,
  SourcePostFollowUpCaptureModel,
  SourceOverviewModel,
  SourceStageSummaryModel,
  SourceSummaryModel,
  SourceSummarySectionModel,
} from '../src/contracts';
import { createScfdClient } from '../src/kit';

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
function runOf(status: string, minutesAgo: number, reason?: string): SourcePostFollowUpCaptureModel {
  return {
    runId: `run-${status}-${minutesAgo}`,
    pipelineId: 'concerts',
    at: new Date(now.getTime() - minutesAgo * 60_000).toISOString(),
    status: status as SourcePostFollowUpCaptureModel['status'],
    ...(reason ? { reason } : {}),
    newPosts: 4,
    found: 23,
  };
}

const quiet = (kind: SourceStageSummaryModel['kind']): SourceStageSummaryModel => ({
  kind,
  mode: 'onDemand',
  overdue: false,
});

/** A section with the given stages; the rest are on demand and have not run. */
function sectionOf(pipelineId: string, ...stages: SourceStageSummaryModel[]): SourceSummarySectionModel {
  return {
    pipelineId,
    name: pipelineId,
    subscribers: 0,
    stages: (['postPreviewCapture', 'postFollowUpCapture', 'postContentProcessing'] as const).map(
      (kind) => stages.find((stage) => stage.kind === kind) ?? quiet(kind),
    ),
  };
}

const labels: Readonly<Record<string, string>> = { concerts: 'Concerts', theatre: 'Theatre', expo: 'Expo' };
const sectionLabel = (id: string) => labels[id] ?? id;

describe('attention', () => {
  const attention: SourceAttentionModel[] = [
    { kind: 'backlog', severity: 'warning', pipelineId: 'concerts', stageKind: 'postFollowUpCapture', count: 12 },
    {
      kind: 'stageFailed',
      severity: 'danger',
      pipelineId: 'concerts',
      stageKind: 'postPreviewCapture',
      at: runOf('failed', 35).at,
      reason: 'rate_limited',
    },
    { kind: 'hostPaused', severity: 'warning', reason: 'rateLimited' },
    { kind: 'consecutiveFailures', severity: 'danger', count: 3 },
    { kind: 'runsNeedAttention', severity: 'warning', count: 1, at: runOf('failed', 35).at },
    {
      kind: 'backlog',
      severity: 'warning',
      pipelineId: 'expo',
      stageKind: 'postFollowUpCapture',
      count: 4,
      at: runOf('failed', 5).at,
    },
    {
      kind: 'stageFailed',
      severity: 'danger',
      pipelineId: 'theatre',
      stageKind: 'postContentProcessing',
      at: runOf('failed', 10).at,
    },
  ];
  const summary: SourceSummaryModel = {
    sourceId: 'anons',
    sections: [
      sectionOf(
        'concerts',
        {
          kind: 'postPreviewCapture',
          mode: 'scheduled',
          every: 'PT15M',
          overdue: false,
          lastRun: runOf('failed', 35, 'rate_limited'),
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
        'The host is paused · rate limited',
      ],
      ['Post Content Processing failed'],
      ['Post Preview Capture failed · rate limited', 'Post FollowUp Capture backlog · 12 waiting'],
      ['Post FollowUp Capture backlog · 4 waiting'],
    ]);
    expect(groups.flatMap((group) => group.rows.map((row) => row.tab))).toEqual([
      'activity',
      'activity',
      'activity',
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
    const named: SourceSummaryModel = {
      ...summary,
      attention: [
        { kind: 'refusal', severity: 'danger', pipelineId: 'concerts', at: runOf('failed', 1).at, reason: 'challenge' },
        { kind: 'backlog', severity: 'warning', pipelineId: 'concerts', stageKind: 'postFollowUpCapture', count: 12 },
      ],
    };
    const groups = attentionGroups(named, { workerOff: false, sectionLabel });
    expect(groups.map((group) => [group.label, group.rows.map((row) => row.kind)])).toEqual([
      [undefined, ['refusal']],
      ['Concerts', ['backlog']],
    ]);
  });

  it('says one muted line when nothing needs the operator, and the worker row instead when the worker is off', async () => {
    const healthy = await mountOverview({ sourceId: 'anons', sections: [], attention: [], days: [] });
    const panel = healthy.get('[aria-label="Attention"]');
    expect(panel.get('[data-attention-healthy]').text()).toBe('Nothing needs attention');
    expect(panel.findAll('p').map((line) => line.text())).toEqual(['Nothing needs attention']);
    expect(panel.find('[data-attention]').exists()).toBe(false);

    const workerOff = await mountOverview({ sourceId: 'anons', sections: [], attention: [], days: [] }, false);
    const rows = workerOff.get('[aria-label="Attention"]');
    expect(rows.find('[data-attention-healthy]').exists()).toBe(false);
    expect(rows.get('[data-attention="workerOff"]').text()).toContain('The SCFD worker is off');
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
    // A finger reaches 44px around the link; the row's 12px padding holds that reach.
    expect(link.classes()).toEqual(expect.arrayContaining(['relative', 'pointer-coarse:after:absolute']));
    expect(link.attributes('href')).toBe('/sources/anons/pipelines');
    await link.trigger('click');
    expect(session.focusedPipelineId.value).toBe('concerts');
    expect(session.navigation.value?.go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'pipelines' });
    expect(panel.get('[data-attention="hostPaused"] a').attributes('href')).toBe('/sources/anons/settings');
  });
});

describe('layout', () => {
  it('opens with Attention then Categories in one row, two equal columns from 54rem, Activity full width below', async () => {
    const wrapper = await mountOverview({ sourceId: 'anons', sections: [], attention: [], days: [] });
    const root = wrapper.get('[data-overview-row]').element.parentElement!;
    expect(root.classList).toContain('@container/overview');
    const row = wrapper.get('[data-overview-row]');
    // Below the breakpoint the row is one column, so the panels stack in their order, Attention first.
    expect(row.classes()).toEqual(expect.arrayContaining(['grid', '@min-[54rem]/overview:grid-cols-2']));
    expect(row.classes().some((name) => /^(sm|md|lg|xl|2xl):grid-cols|^grid-cols-/.test(name))).toBe(false);
    expect(Array.from(row.element.children).map((panel) => panel.getAttribute('data-overview-panel'))).toEqual([
      'attention',
      'categories',
    ]);
    expect(row.get('[data-overview-panel="categories"] h2').text()).toBe('Categories');
    // Activity is the root's next child, outside the row, so it spans the full width.
    expect(row.element.nextElementSibling?.getAttribute('data-overview-panel')).toBe('activity');
    expect(wrapper.findAll('[data-overview-panel]').map((panel) => panel.attributes('data-overview-panel'))).toEqual([
      'attention',
      'categories',
      'activity',
    ]);
  });

  it('turns a category on through the session from its tile', async () => {
    const wrapper = await mountOverview({ sourceId: 'anons', sections: [], attention: [], days: [] });
    const theatre = wrapper.get('[data-overview-panel="categories"] [data-tile="https://anons.uz/theatre"]');
    expect(theatre.attributes('aria-pressed')).toBe('false');
    await theatre.trigger('click');
    expect(session.setSectionCollecting).toHaveBeenCalledWith('anons', listed[1], true);
  });
});

describe('reasons', () => {
  it('shows a reason only when it says more than the status', () => {
    expect(distinctReasonWords('cancelled', 'cancelled')).toBeUndefined();
    expect(distinctReasonWords('partial', 'page_limit')).toBe('page limit');
    expect(distinctReasonWords('completed', 'exhausted')).toBeUndefined();
    expect(distinctReasonWords('failed', 'rate_limited')).toBe('rate limited');
    expect(
      attentionFact(
        {
          kind: 'stageFailed',
          severity: 'danger',
          pipelineId: 'concerts',
          stageKind: 'postContentProcessing',
          reason: 'failed',
        },
        { stage: 'Post Content Processing' },
      ),
    ).toBe('Post Content Processing failed');
  });
});

describe('the summary read', () => {
  it('reads the summary again when a section’s last run changes', async () => {
    const wrapper = await mountOverview({ sourceId: 'anons', sections: [], attention: [], days: [] });
    const read = session.client.value!.getSourceSummary as ReturnType<typeof vi.fn>;
    expect(read).toHaveBeenCalledTimes(1);
    await wrapper.setProps({ source: { ...source, newPostsDaily: [1] } });
    await flushPromises();
    expect(read).toHaveBeenCalledTimes(1);
    await wrapper.setProps({
      source: {
        ...source,
        sections: [{ ...section, lastRun: { ...runOf('completed', 1), kind: 'postPreviewCapture' } }],
      },
    });
    await flushPromises();
    expect(read).toHaveBeenCalledTimes(2);
  });

  it('reads the summary route and refuses a malformed body', async () => {
    const body: SourceSummaryModel = { sourceId: 's', sections: [sectionOf('a')], attention: [], days: [] };
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: body }));
    const api = createScfdClient({ fetch });
    const result = await api.getSourceSummary!('source 1');
    expect(result.ok && result.value).toEqual(body);
    expect(new URL(String(fetch.mock.calls[0]![0]), 'https://console.example/').pathname).toBe(
      '/api/sources/source%201/summary',
    );
    for (const broken of [
      [],
      { ...body, sections: undefined },
      { ...body, sections: [{ ...sectionOf('a'), stages: [{ kind: 'capture', mode: 'onDemand', overdue: false }] }] },
      { ...body, attention: [{ kind: 'backlog', severity: 'info' }] },
    ]) {
      const client = createScfdClient({ fetch: vi.fn(async () => Response.json({ data: broken })) });
      expect((await client.getSourceSummary!('s')).ok).toBe(false);
    }
  });
});

const section = {
  pipelineId: 'concerts',
  name: 'Anons · Concerts',
  collecting: false,
  paused: false,
  posts: 0,
  subscribers: 0,
} satisfies SourceOverviewModel['sections'][number];

const source: SourceOverviewModel = {
  sourceId: 'anons',
  name: 'Anons.uz',
  handle: 'anons.uz',
  family: 'site',
  state: 'needsAttention',
  sourceState: 'active',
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
async function mountOverview(summary: SourceSummaryModel, worker?: boolean) {
  session = {
    client: shallowRef({
      pipelineStages: {},
      getSourceSummary: vi.fn(async () => ResultExtensions.ok(summary)),
    }),
    containerId: ref('container'),
    localWorkerEnabled: ref(worker),
    canOperate: ref(true),
    canWrite: () => true,
    focusedPipelineId: ref(''),
    pipelineOf: () => undefined,
    sectionLabel,
    pending: ref(false),
    pipelines: shallowRef([]),
    sectionsOf: () => listed,
    capabilities: shallowRef({ anons: { workKinds: ['capture'] } }),
    capabilityErrors: shallowRef({}),
    canCapture: () => true,
    sourceOf: () => undefined,
    setSectionCollecting: vi.fn(async () => true),
    setPipelineCollecting: vi.fn(async () => true),
    navigation: ref({
      href: (place: { kind: string; id?: string; tab?: string }) => `/sources/${place.id}/${place.tab ?? ''}`,
      go: vi.fn(),
    }),
  } as unknown as ScfdConsole;
  const wrapper = mount(SourceOverviewTab, { props: { source }, attachTo: document.body });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}
