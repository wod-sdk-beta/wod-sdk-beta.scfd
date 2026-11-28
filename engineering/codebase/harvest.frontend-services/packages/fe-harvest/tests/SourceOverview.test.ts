import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wow-two-beta/fe/foundation/results';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { HarvestConsole } from '../src/admin/harvestConsole/HarvestConsole';
import SourceOverviewTab from '../src/admin/harvestConsole/SourceOverviewTab.vue';
import {
  attentionGroups,
  onlyOnDemand,
  stageCellOf,
  summarySectionRows,
} from '../src/admin/harvestConsole/SourceSummary';
import {
  attentionFact,
  cadenceWords,
  dateTimeOf,
  distinctReasonWords,
  stageNextWords,
  stageTipLines,
} from '../src/admin/harvestConsole/SourceWords';
import type {
  SourceAttentionModel,
  SourceHarvestModel,
  SourceOverviewModel,
  SourceStageSummaryModel,
  SourceSummaryModel,
  SourceSummarySectionModel,
} from '../src/contracts';
import { createHarvestClient } from '../src/kit';

let session: HarvestConsole;
vi.mock('../src/admin/harvestConsole/HarvestConsole', () => ({ useHarvestConsole: () => session }));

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
function runOf(status: string, minutesAgo: number, reason?: string): SourceHarvestModel {
  return {
    runId: `run-${status}-${minutesAgo}`,
    pipelineId: 'concerts',
    at: new Date(now.getTime() - minutesAgo * 60_000).toISOString(),
    status: status as SourceHarvestModel['status'],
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
    stages: (['discover', 'harvest', 'process'] as const).map(
      (kind) => stages.find((stage) => stage.kind === kind) ?? quiet(kind),
    ),
  };
}

const labels: Readonly<Record<string, string>> = { concerts: 'Concerts', theatre: 'Theatre', expo: 'Expo' };
const sectionLabel = (id: string) => labels[id] ?? id;

describe('attention', () => {
  const attention: SourceAttentionModel[] = [
    { kind: 'backlog', severity: 'warning', pipelineId: 'concerts', stageKind: 'harvest', count: 12 },
    {
      kind: 'stageFailed',
      severity: 'danger',
      pipelineId: 'concerts',
      stageKind: 'discover',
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
      stageKind: 'harvest',
      count: 4,
      at: runOf('failed', 5).at,
    },
    {
      kind: 'stageFailed',
      severity: 'danger',
      pipelineId: 'theatre',
      stageKind: 'process',
      at: runOf('failed', 10).at,
    },
  ];
  const summary: SourceSummaryModel = {
    sourceId: 'anons',
    sections: [
      sectionOf(
        'concerts',
        {
          kind: 'discover',
          mode: 'scheduled',
          every: 'PT15M',
          overdue: false,
          lastRun: runOf('failed', 35, 'rate_limited'),
        },
        {
          ...quiet('harvest'),
          pending: 12,
        },
      ),
      { ...sectionOf('theatre', { ...quiet('process'), lastRun: runOf('failed', 10) }), name: 'Theatre' },
      { ...sectionOf('expo', { ...quiet('harvest'), pending: 4 }), name: 'Expo' },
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
        'The harvest worker is off on this server · queued runs wait',
        '1 run needs attention',
        'The host is paused · rate limited',
      ],
      ['Process failed'],
      ['Discover failed · rate limited', 'Harvest backlog · 12 waiting'],
      ['Harvest backlog · 4 waiting'],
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
        { kind: 'backlog', severity: 'warning', pipelineId: 'concerts', stageKind: 'harvest', count: 12 },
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
    expect(panel.get('[data-attention-healthy]').text()).toBe(
      'Nothing needs you · no failures, pauses or refusals in 7 days',
    );
    expect(panel.find('[data-attention]').exists()).toBe(false);

    const workerOff = await mountOverview({ sourceId: 'anons', sections: [], attention: [], days: [] }, false);
    const rows = workerOff.get('[aria-label="Attention"]');
    expect(rows.find('[data-attention-healthy]').exists()).toBe(false);
    expect(rows.get('[data-attention="workerOff"]').text()).toContain('The harvest worker is off');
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
    expect(failed.text()).toContain('Discover failed · rate limited');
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

describe('stage cells', () => {
  it('reads the next run as in, overdue, due or on demand, and never as a past clock', () => {
    expect(stageNextWords({ mode: 'scheduled', nextDueAt: '2026-11-28T14:10:00Z', overdue: false }, now)).toEqual({
      text: 'in 2 h 10 min',
      tone: 'default',
    });
    expect(stageNextWords({ mode: 'scheduled', nextDueAt: '2026-11-25T12:00:00Z', overdue: true }, now)).toEqual({
      text: 'overdue 3 d',
      tone: 'warning',
    });
    expect(stageNextWords({ mode: 'scheduled', nextDueAt: '2026-11-28T11:58:00Z', overdue: false }, now).text).toBe(
      'due now',
    );
    expect(stageNextWords({ mode: 'onDemand', overdue: false }, now)).toEqual({ text: 'on demand', tone: 'muted' });
    expect(cadenceWords('PT5M')).toBe('5 min');
    expect(cadenceWords('PT90M')).toBe('1 h 30 min');
    expect(cadenceWords('P1D')).toBe('1 d');
  });

  it('shows a running stage’s active run, and the last result with its age otherwise', () => {
    const section = sectionOf(
      'concerts',
      {
        kind: 'process',
        mode: 'scheduled',
        every: 'PT5M',
        nextDueAt: '2026-11-28T12:03:00Z',
        overdue: false,
        lastRun: runOf('completed', 7),
        activeRun: runOf('running', 2),
      },
      {
        kind: 'discover',
        mode: 'scheduled',
        every: 'PT6H',
        overdue: false,
        lastRun: runOf('partial', 190, 'page_limit'),
      },
    );
    const running = stageCellOf(section, 'process', now);
    expect(running.result).toEqual({ status: 'running', tone: 'info', age: '2 min' });
    expect(running.cadence).toBe('5 min');
    expect(running.next?.text).toBe('in 3 min');
    const discover = stageCellOf(section, 'discover', now, 'Open in Pipelines');
    expect(discover.result).toEqual({ status: 'partial', tone: 'warning', age: '3 h' });
    expect(discover.tip.map((line) => line.text)).toEqual([
      'Discover',
      dateTimeOf(runOf('partial', 190).at),
      'Partial · page limit',
      '23 found',
      'Open in Pipelines',
    ]);
    expect(discover.tip.at(-1)?.tone).toBe('muted');
    expect(stageCellOf(section, 'harvest', now).result).toBeUndefined();
  });

  it('draws the cells in a table with a stage column each and opens Pipelines on the section from a cell', async () => {
    const wrapper = await mountOverview({
      sourceId: 'anons',
      sections: [
        sectionOf('concerts', {
          kind: 'discover',
          mode: 'scheduled',
          every: 'PT6H',
          nextDueAt: '2026-11-25T12:00:00Z',
          overdue: true,
          lastRun: runOf('completed', 60 * 24 * 3 + 360),
        }),
      ],
      attention: [],
      days: [],
    });
    const cell = wrapper.get('[data-stage-cell="discover"]');
    expect(cell.text()).toContain('completed');
    expect(cell.text()).toContain('6 h');
    expect(cell.get('[data-stage-next]').text()).toBe('overdue 3 d');
    expect(cell.get('[data-stage-next]').classes()).toContain('text-warning');
    // Stacked below md, a stage line is 32px under a mouse and 44px under a finger, with the coarse hit area on it.
    expect(cell.classes()).toEqual(
      expect.arrayContaining([
        'max-md:h-8',
        'max-md:pointer-coarse:h-11',
        'md:flex-col',
        'pointer-coarse:after:absolute',
      ]),
    );
    expect(wrapper.get('[data-stage-cell="harvest"] [data-stage-next]').text()).toBe('on demand');
    await cell.trigger('click');
    expect(session.focusedPipelineId.value).toBe('concerts');
    expect(session.navigation.value?.go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'pipelines' });
  });
});

describe('reasons', () => {
  it('shows a reason only when it says more than the status', () => {
    expect(distinctReasonWords('cancelled', 'cancelled')).toBeUndefined();
    expect(distinctReasonWords('partial', 'page_limit')).toBe('page limit');
    expect(distinctReasonWords('completed', 'exhausted')).toBeUndefined();
    expect(distinctReasonWords('failed', 'rate_limited')).toBe('rate limited');
    const cancelled = {
      kind: 'process',
      mode: 'onDemand',
      overdue: false,
      lastRun: runOf('cancelled', 120, 'cancelled'),
    } as const;
    expect(stageTipLines('Process', cancelled).map((line) => line.text)).not.toContain('Cancelled · cancelled');
    expect(stageTipLines('Process', cancelled)[2]).toEqual({ text: 'Cancelled', tone: 'warning' });
    expect(
      attentionFact(
        { kind: 'stageFailed', severity: 'danger', pipelineId: 'concerts', stageKind: 'process', reason: 'failed' },
        { stage: 'Process' },
      ),
    ).toBe('Process failed');
  });
});

describe('the Pipelines panel', () => {
  const idle = (id: string) =>
    sectionOf(id, {
      kind: 'discover',
      mode: 'scheduled',
      every: 'PT1H',
      nextDueAt: '2026-11-28T12:40:00Z',
      overdue: false,
    });
  const failing = (id: string) =>
    sectionOf(id, { kind: 'discover', mode: 'onDemand', overdue: false, lastRun: runOf('failed', 5) });

  it('puts the sections that need a look first and folds the rest after three', () => {
    const sections = [idle('a'), idle('b'), idle('c'), idle('d'), failing('e')];
    const { shown, folded } = summarySectionRows(sections, now);
    expect(shown.map((section) => section.pipelineId)).toEqual(['e', 'a', 'b']);
    expect(folded.map((section) => section.pipelineId)).toEqual(['c', 'd']);
    const many = summarySectionRows([failing('a'), failing('b'), idle('c'), failing('d'), failing('e')], now);
    expect(many.shown.map((section) => section.pipelineId)).toEqual(['a', 'b', 'd', 'e']);
    expect(many.folded.map((section) => section.pipelineId)).toEqual(['c']);
    expect(summarySectionRows([idle('a'), idle('b')], now).folded).toEqual([]);
  });

  it('opens the folded sections behind N more', async () => {
    const wrapper = await mountOverview({
      sourceId: 'anons',
      sections: [idle('a'), idle('b'), idle('c'), idle('d'), failing('e')],
      attention: [],
      days: [],
    });
    const rows = () => wrapper.findAll('tbody tr').map((row) => row.attributes('data-section'));
    expect(rows()).toEqual(['e', 'a', 'b']);
    const more = wrapper.get('button[data-more-sections]');
    expect(more.text()).toBe('2 more');
    expect(more.attributes('aria-expanded')).toBe('false');
    await more.trigger('click');
    expect(rows()).toEqual(['e', 'a', 'b', 'c', 'd']);
    expect(more.text()).toBe('Show fewer');
  });

  it('says a source with only on-demand stages runs nothing automatically', async () => {
    expect(onlyOnDemand([sectionOf('a'), sectionOf('b')])).toBe(true);
    expect(onlyOnDemand([sectionOf('a'), idle('b')])).toBe(false);
    expect(onlyOnDemand([])).toBe(false);
    const wrapper = await mountOverview({
      sourceId: 'anons',
      sections: [sectionOf('a'), sectionOf('b')],
      attention: [],
      days: [],
    });
    expect(wrapper.get('[data-on-demand]').text()).toBe('No automatic runs · 2 sections on demand');
    expect(wrapper.text()).not.toContain('No section has a harvest action enabled');
  });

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
        sections: [{ ...section, lastRun: { ...runOf('completed', 1), kind: 'discover' } }],
      },
    });
    await flushPromises();
    expect(read).toHaveBeenCalledTimes(2);
  });
});

describe('the summary read', () => {
  it('reads the summary route and refuses a malformed body', async () => {
    const body: SourceSummaryModel = { sourceId: 's', sections: [sectionOf('a')], attention: [], days: [] };
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: body }));
    const api = createHarvestClient({ fetch });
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
      const client = createHarvestClient({ fetch: vi.fn(async () => Response.json({ data: broken })) });
      expect((await client.getSourceSummary!('s')).ok).toBe(false);
    }
  });
});

const section = {
  pipelineId: 'concerts',
  name: 'Anons · Concerts',
  harvesting: false,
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
    navigation: ref({
      href: (place: { kind: string; id?: string; tab?: string }) => `/sources/${place.id}/${place.tab ?? ''}`,
      go: vi.fn(),
    }),
  } as unknown as HarvestConsole;
  const wrapper = mount(SourceOverviewTab, { props: { source }, attachTo: document.body });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}
