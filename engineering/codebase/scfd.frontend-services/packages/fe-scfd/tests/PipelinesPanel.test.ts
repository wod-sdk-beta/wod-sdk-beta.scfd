import { defineComponent, h, shallowRef, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { CircleAlert, CircleCheck, CircleMinus, CirclePause, Clock, LoaderCircle } from 'lucide-vue-next';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { ContentSourceOverviewModel, PipelineModel, RunModel } from '../src/contracts';
import PipelinesPanel from '../src/admin/scfdConsole/PipelinesPanel.vue';
import { FetchOutcomeType, RunReasonType } from '../src/contracts';
import { hasIcon } from './Icons';
import { spokenText } from './SpokenText';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

/** Renders a link with the place it names, so a test can read where it goes. */
const LinkStub = defineComponent({
  inheritAttrs: true,
  props: { to: { type: Object as PropType<Record<string, unknown>>, required: true } },
  setup(props, { slots }) {
    return () => h('a', { 'data-to': JSON.stringify(props.to) }, slots.default?.());
  },
});

type ReadState = 'loading' | 'ready' | 'unavailable' | 'stale';

const pipelineOf = (id: string, fields: Partial<PipelineModel> = {}): PipelineModel =>
  ({ id, contentSourceId: 'afisha', status: 'active', schedules: [], ...fields }) as PipelineModel;
let runIds = 0;
const runOf = (pipelineId: string, fields: Partial<RunModel>): RunModel =>
  ({
    id: `r${++runIds}`,
    pipelineId,
    type: 'postPreviewCapture',
    status: 'completed',
    queuedAtUtc: '2026-11-30T08:00:00Z',
    finishedAtUtc: '2026-11-30T08:05:00Z',
    captured: 0,
    unchanged: 0,
    discovered: 0,
    failed: 0,
    pages: 1,
    requests: 1,
    bytes: 0,
    // The server's `RunAttention` rule, whose answer every run carries.
    isAttentionNeeded:
      fields.status === 'failed' ||
      fields.status === 'interrupted' ||
      (fields.status === 'partial' &&
        fields.completionReasonType !== RunReasonType.PageLimit &&
        fields.completionReasonType !== RunReasonType.ItemLimit),
    ...fields,
  }) as RunModel;

function show(
  pipelines: readonly PipelineModel[],
  runs: readonly RunModel[] = [],
  runsState: ReadState = 'ready',
  overview?: ContentSourceOverviewModel,
) {
  const retryRuns = vi.fn(() => Promise.resolve());
  session = {
    loaded: shallowRef(true),
    pipelines: shallowRef(pipelines),
    runs: shallowRef(runs),
    can: () => true,
    sourceName: () => 'Afisha.uz',
    overviewOf: () => overview,
    pipelineLabel: (pipeline: PipelineModel) => pipeline.name ?? pipeline.id,
    runsState: shallowRef(runsState),
    retryRuns,
  } as unknown as ScfdConsole;
  const wrapper = mount(PipelinesPanel, { global: { stubs: { ConsoleLink: LinkStub } } });
  wrappers.push(wrapper);
  return { wrapper, retryRuns };
}
const rowOf = (wrapper: ReturnType<typeof mount>, id: string) => wrapper.get(`[data-pipeline-row="${id}"]`);
const filterNamed = (wrapper: ReturnType<typeof mount>, value: string) =>
  wrapper.get(`[aria-label="Filter sections"] [data-filter-option="${value}"]`);

describe('needs attention', () => {
  it('counts sections by the console rule: a limit stop is normal, a failing stage and an auto-off are not', () => {
    const { wrapper } = show(
      [
        pipelineOf('limit', { name: 'Limit' }),
        pipelineOf('partial', { name: 'Partial' }),
        pipelineOf('stage', { name: 'Stage' }),
        pipelineOf('off', {
          name: 'Off',
          autoOff: { atUtc: '2026-11-30T07:00:00Z', runId: 'r-off', failures: 3, reasonType: FetchOutcomeType.Blocked },
        }),
        pipelineOf('quiet', { name: 'Quiet' }),
      ],
      [
        runOf('limit', { status: 'partial', completionReasonType: RunReasonType.PageLimit, failed: 2 }),
        runOf('partial', { status: 'partial', completionReasonType: RunReasonType.SourceOutcome }),
        runOf('stage', { type: 'postPreviewCapture', queuedAtUtc: '2026-11-30T09:00:00Z' }),
        runOf('stage', { type: 'postContentProcessing', status: 'failed', queuedAtUtc: '2026-11-30T08:30:00Z' }),
        runOf('quiet', { status: 'paused', failed: 1 }),
      ],
    );

    expect(filterNamed(wrapper, 'attention').attributes('aria-label')).toBe('Needs attention 3');
    expect(filterNamed(wrapper, 'active').attributes('aria-label')).toBe('In flight 1');
  });

  it("takes the server's own verdict when the run carries one", () => {
    const { wrapper } = show(
      [pipelineOf('p1')],
      [runOf('p1', { status: 'partial', completionReasonType: RunReasonType.SourceOutcome, isAttentionNeeded: false })],
    );
    expect(filterNamed(wrapper, 'attention').attributes('aria-label')).toBe('Needs attention 0');
  });
});

describe('stage chips', () => {
  it("tones each stage by that stage's own latest run and names its pipeline by initials, in full in its tooltip", async () => {
    const { wrapper } = show(
      [pipelineOf('p1', { name: 'Fashion' })],
      [
        runOf('p1', { type: 'postPreviewCapture', status: 'completed', queuedAtUtc: '2026-11-30T09:00:00Z' }),
        runOf('p1', { type: 'postContentProcessing', status: 'failed', queuedAtUtc: '2026-11-30T08:00:00Z' }),
        runOf('p1', { type: 'postContentProcessing', status: 'completed', queuedAtUtc: '2026-11-29T08:00:00Z' }),
      ],
    );
    const chip = (kind: string) => rowOf(wrapper, 'p1').get(`[data-stage-chip="${kind}"]`);

    expect(chip('postPreviewCapture').get('[data-variant]').attributes('data-variant')).toBe('success');
    expect(chip('postContentProcessing').get('[data-variant]').attributes('data-variant')).toBe('danger');
    expect(chip('postFollowUpCapture').get('[data-variant]').attributes('data-variant')).toBe('dashed');
    expect(chip('postPreviewCapture').text()).toMatch(/^PPC/);
    expect(chip('postFollowUpCapture').text()).toBe('PFC');
    expect(chip('postContentProcessing').text()).toMatch(/^PCP/);
    expect(chip('postContentProcessing').text()).not.toContain('post content processing');
    expect(chip('postContentProcessing').attributes('title')).toBeUndefined();
    expect(chip('postContentProcessing').attributes('aria-label')).toMatch(
      /^Open Post Content Processing pipeline for Fashion: failed /,
    );
    expect(chip('postFollowUpCapture').attributes('aria-label')).toBe(
      'Open Post FollowUp Capture pipeline for Fashion',
    );
    expect(JSON.parse(chip('postContentProcessing').attributes('data-to')!)).toEqual({
      kind: 'pipeline',
      id: 'p1',
      stage: 'postContentProcessing',
    });
    await chip('postFollowUpCapture').trigger('focus');
    await vi.waitFor(() =>
      expect(document.body.querySelector('[role="tooltip"]')?.textContent).toBe('Post FollowUp Capture'),
    );
  });

  it.each([
    ['queued', Clock],
    ['running', LoaderCircle],
    ['completed', CircleCheck],
    ['partial', CirclePause],
    ['failed', CircleAlert],
    ['cancelled', CircleMinus],
    ['interrupted', CirclePause],
    ['paused', CirclePause],
  ] as const)('marks a %s run as the canvas marks a step, so its colour is not alone in saying it', (status, icon) => {
    const { wrapper } = show([pipelineOf('p1')], [runOf('p1', { type: 'postPreviewCapture', status })]);
    const chip = (kind: string) => rowOf(wrapper, 'p1').get(`[data-stage-chip="${kind}"]`);
    expect(hasIcon(wrapper, chip('postPreviewCapture').element, icon)).toBe(true);
    expect(chip('postPreviewCapture').findAll('svg')).toHaveLength(1);
    expect(chip('postFollowUpCapture').find('svg').exists()).toBe(false);
  });

  it('marks a chip whose run came only after the first draw, and changes the mark with the status', async () => {
    const { wrapper } = show([pipelineOf('p1')]);
    const runs = session.runs as unknown as { value: readonly RunModel[] };
    const chip = () => rowOf(wrapper, 'p1').get('[data-stage-chip="postPreviewCapture"]');
    expect(chip().find('svg').exists()).toBe(false);
    for (const [status, icon] of [
      ['running', LoaderCircle],
      ['failed', CircleAlert],
    ] as const) {
      runs.value = [runOf('p1', { type: 'postPreviewCapture', status })];
      await flushPromises();
      expect(hasIcon(wrapper, chip().element, icon)).toBe(true);
    }
  });

  it("keeps the Last run cell for the run in flight and names its stage, and the next run's, by initials", async () => {
    const next = {
      type: 'postContentProcessing',
      modeType: 'interval',
      every: 'PT2H',
      isEnabled: true,
      nextDueAtUtc: '2026-11-30T10:00:00Z',
    } as PipelineModel['schedules'][number];
    const loaded = { contentSourceId: 'afisha', isAvailable: true, status: 'idle', sections: [] };
    const { wrapper } = show(
      [pipelineOf('busy', { schedules: [next] }), pipelineOf('idle')],
      [
        runOf('busy', { type: 'postFollowUpCapture', status: 'running', finishedAtUtc: undefined }),
        runOf('idle', { status: 'completed' }),
      ],
      'ready',
      loaded as unknown as ContentSourceOverviewModel,
    );
    expect(wrapper.findAll('thead th').map((header) => header.text())).toEqual([
      'Section and pipelines',
      'Last run',
      'Next run',
    ]);
    const stage = rowOf(wrapper, 'busy').get('[data-run-stage]');
    expect(stage.get('[aria-hidden="true"]').text()).toBe('PFC');
    expect(spokenText(stage.element)).toBe('Post FollowUp Capture');
    expect(stage.attributes('aria-label')).toBeUndefined();
    expect(stage.attributes('tabindex')).toBe('0');
    expect(rowOf(wrapper, 'busy').text()).toContain('running');
    // The run in flight shows when it ran, through the facts row every run surface shares.
    expect(rowOf(wrapper, 'busy').find('[data-run-facts] [data-fact="ran"]').exists()).toBe(true);
    const nextStage = rowOf(wrapper, 'busy').get('[data-next-stage]');
    expect(nextStage.get('[aria-hidden="true"]').text()).toBe('PCP');
    expect(spokenText(nextStage.element)).toBe('Post Content Processing');
    expect(nextStage.attributes('tabindex')).toBe('0');
    expect(rowOf(wrapper, 'idle').text()).toContain('Nothing in flight');
    await stage.trigger('focus');
    await vi.waitFor(() =>
      expect(document.body.querySelector('[role="tooltip"]')?.textContent).toBe('Post FollowUp Capture'),
    );
  });
});

describe('auto-off and state', () => {
  it('shows the auto-off reason at every width and links its run', () => {
    const { wrapper } = show([
      pipelineOf('p1', {
        autoOff: {
          atUtc: '2026-11-30T07:00:00Z',
          runId: 'r-off',
          failures: 3,
          reasonType: FetchOutcomeType.RateLimited,
        },
      }),
    ]);
    const autoOff = rowOf(wrapper, 'p1').get('[data-auto-off]');
    // It sits under `Last run`, the column every width keeps (`ConsoleLooks.browser.ts`), never under `Next run`.
    const column = rowOf(wrapper, 'p1')
      .findAll('th, td')
      .findIndex((cell) => cell.element.contains(autoOff.element));
    expect(wrapper.findAll('thead th')[column]!.text()).toBe('Last run');
    expect(autoOff.text()).toContain('Turned off after 3 failed runs');
    expect(autoOff.text()).toContain('Last run ended rate limited');
    expect(JSON.parse(autoOff.get('a').attributes('data-to')!)).toEqual({ kind: 'pipeline', id: 'p1', run: 'r-off' });
  });

  it('shows a section that is not active as a lowercase state pill in the Last run cell', () => {
    const { wrapper } = show([pipelineOf('p1', { status: 'proposed' })]);
    expect(rowOf(wrapper, 'p1').get('[data-pipeline-state]').text()).toBe('proposed');
  });
});

describe('run history reads', () => {
  it('says "No runs yet" only after a successful empty read', () => {
    const ready = rowOf(show([pipelineOf('p1')]).wrapper, 'p1');
    const loading = rowOf(show([pipelineOf('p1')], [], 'loading').wrapper, 'p1');
    expect(ready.text()).toContain('No runs yet');
    expect(loading.text()).not.toContain('No runs yet');
    expect(loading.find('[data-runs-loading]').exists()).toBe(true);
  });

  it('says once, above the list, that the runs could not be read, with one Retry', async () => {
    const { wrapper, retryRuns } = show([pipelineOf('p1'), pipelineOf('p2')], [], 'unavailable');
    expect(wrapper.findAll('[data-runs-failed]')).toHaveLength(1);
    expect(wrapper.get('[data-runs-failed]').text()).toContain('The runs could not be loaded.');
    expect(rowOf(wrapper, 'p1').text()).not.toContain('could not be loaded');
    expect(rowOf(wrapper, 'p1').text()).not.toContain('No runs yet');
    const retries = wrapper.findAll('button[aria-label="Retry: The runs"]');
    expect(retries).toHaveLength(1);
    await retries[0]!.trigger('click');
    await flushPromises();
    expect(retryRuns).toHaveBeenCalledTimes(1);
  });

  it('says the history is stale after its latest read failed and keeps its runs', () => {
    const { wrapper } = show([pipelineOf('p1')], [runOf('p1', { status: 'completed' })], 'stale');
    expect(wrapper.get('[data-runs-failed]').text()).toContain('could not be refreshed. This is the last good read.');
    const chip = rowOf(wrapper, 'p1').get('[data-stage-chip="postPreviewCapture"] [data-variant]');
    expect(chip.attributes('data-variant')).toBe('success');
  });
});

describe('filter strip', () => {
  it('holds the search, the pills and the count in one strip, and clears them', async () => {
    const { wrapper } = show(
      [pipelineOf('a', { name: 'Fashion' }), pipelineOf('b', { name: 'Events' })],
      [runOf('a', { status: 'failed' })],
    );
    const strip = wrapper.get('[data-pipelines-filters]');
    expect(strip.find('input[aria-label="Search pipelines"]').exists()).toBe(true);
    expect(strip.find('[aria-label="Filter sections"]').exists()).toBe(true);
    expect(strip.get('[data-filter-summary-count]').text()).toContain('2 of 2');

    await filterNamed(wrapper, 'attention').trigger('click');
    expect(wrapper.findAll('[data-pipeline-row]')).toHaveLength(1);
    expect(strip.get('[data-filter-summary-count]').text()).toContain('1 of 2');

    await strip.get('[data-filter-summary-clear]').trigger('click');
    expect(wrapper.findAll('[data-pipeline-row]')).toHaveLength(2);
    expect(filterNamed(wrapper, 'all').attributes('data-pressed')).toBe('true');
  });
});

describe('a source this host has not loaded', () => {
  const overview = {
    contentSourceId: 'afisha',
    isAvailable: false,
    status: 'idle',
    contentSourceStatus: 'active',
    sections: [],
  } as unknown as ContentSourceOverviewModel;
  const stored = { type: 'capture', modeType: 'interval', isEnabled: true, nextDueAtUtc: '2026-11-30T09:00:00Z' };

  it('says so on its rows and counts them as neither in flight nor needing attention', () => {
    const { wrapper } = show(
      [pipelineOf('p1', { name: 'Fairs', status: 'paused' }), pipelineOf('p2', { schedules: [stored] as never })],
      [runOf('p1', { status: 'queued' }), runOf('p1', { status: 'failed' })],
      'ready',
      overview,
    );
    for (const id of ['p1', 'p2']) expect(rowOf(wrapper, id).text()).toContain('not available');
    expect(rowOf(wrapper, 'p1').get('[data-pipeline-state]').attributes('data-pipeline-state')).toBe('paused');
    expect(rowOf(wrapper, 'p2').find('[data-next-stage]').exists()).toBe(false);
    expect(filterNamed(wrapper, 'all').text()).toContain('2');
    expect(filterNamed(wrapper, 'active').text()).toContain('0');
    expect(filterNamed(wrapper, 'attention').text()).toContain('0');
  });

  it('shows no next run while the overview is unread, as it may turn out to be one of these', () => {
    const { wrapper } = show([pipelineOf('p1', { schedules: [stored] as never })]);
    expect(rowOf(wrapper, 'p1').find('[data-next-stage]').exists()).toBe(false);
  });
});
