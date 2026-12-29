import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import { defineComponent, h } from 'vue';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import PipelinePanel from '../src/admin/scfdConsole/PipelinePanel.vue';
import type { ConsolePlace, ScfdConsole } from '../src/admin';
import type { RunModel } from '../src/contracts';
import { ChoicePicker } from '../src/to-extract/presentation/forms/choicePicker';
import type { PipelineStageKind, PipelineStageModel } from '../src/contracts/PipelineStagesModel';
import { createScfdClient } from '../src/kit';
import { FetchOutcomeType } from '../src/contracts';
import { spokenText } from './SpokenText';
import { StageLimits } from './StageLimits';
import { loadViews } from './LoadedViews';

beforeAll(loadViews);

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.history.replaceState(null, '', '/');
});

const run: RunModel = {
  id: 'run-1',
  pipelineId: 'pipeline-1',
  type: 'postPreviewCapture',
  triggerType: 'schedule',
  status: 'failed',
  isAttentionNeeded: true,
  queuedAtUtc: '2026-11-10T08:10:00Z',
  startedAtUtc: '2026-11-10T08:12:00Z',
  finishedAtUtc: '2026-11-10T08:12:04Z',
  captured: 0,
  unchanged: 0,
  discovered: 0,
  failed: 1,
  pages: 1,
  requests: 1,
  bytes: 0,
};

/** The section's stages as the server lists them, out of their run order on purpose. */
const stages: PipelineStageModel[] = [
  {
    type: 'postContentProcessing',
    isAvailable: true,
    options: { batchSize: 10, processor: 'rental-terms@2', model: 'claude-haiku-5-5' },
    limits: StageLimits.postContentProcessing,
    runs: [],
    operationKeys: ['load-capture', 'call-model', 'save-result'],
  },
  {
    type: 'postPreviewCapture',
    isAvailable: true,
    options: { batchSize: 5 },
    limits: StageLimits.postPreviewCapture,
    runs: [],
    operationKeys: ['fetch'],
  },
  {
    type: 'postFollowUpCapture',
    isAvailable: true,
    options: { batchSize: 20 },
    limits: StageLimits.postFollowUpCapture,
    pending: 4,
    runs: [],
  },
];

interface Setup {
  /** Whether the session's read of the run history fails. */
  readonly runsFail?: () => boolean;
  readonly autoOff?: boolean;
  /** This host has not loaded the source's package, so its stages have no run capability. */
  readonly unloaded?: boolean;
  readonly lastRun?: RunModel;
}

function fetchOf({ runsFail = () => false, autoOff = false, unloaded = false, lastRun = run }: Setup) {
  return vi.fn(async (input: RequestInfo | URL) => {
    const url = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
    const reply = (data: unknown) => Response.json({ data });
    if (url.pathname === '/api/content-sources')
      return reply([
        {
          id: 'source-1',
          name: 'Rentals',
          key: 'rentals_example',
          platformInstanceType: 'other',
          url: 'https://rentals.example/',
          readMethod: 'page',
          status: 'active',
        },
      ]);
    if (url.pathname === '/api/pipelines')
      return reply([
        {
          id: 'pipeline-1',
          name: 'Rentals',
          status: 'active',
          contentSourceId: 'source-1',
          scope: {},
          schedules: [],
          ...(autoOff
            ? {
                autoOff: {
                  atUtc: '2026-11-10T08:12:04Z',
                  runId: 'run-1',
                  failures: 3,
                  reasonType: FetchOutcomeType.RateLimited,
                },
              }
            : {}),
        },
      ]);
    if (url.pathname === '/api/content-sources/overview' && unloaded)
      return reply([
        {
          contentSourceId: 'source-1',
          isAvailable: false,
          name: 'Rentals',
          status: 'idle',
          contentSourceStatus: 'active',
          newPostsDaily: [],
          sections: [],
          health: { hostKey: 'rentals.example', minDelayMs: 5000, consecutiveFailures: 0 },
        },
      ]);
    if (url.pathname === '/api/pipelines/pipeline-1/stages')
      return reply(unloaded ? stages.map((stage) => ({ ...stage, isAvailable: false })) : stages);
    if (url.pathname === '/api/runs')
      return runsFail() ? Response.json({ title: 'Unavailable' }, { status: 503 }) : reply([lastRun]);
    if (url.pathname === '/api/runs/run-1') return reply(lastRun);
    return reply([]);
  });
}

async function show(
  props: { stage?: PipelineStageKind; tab?: 'canvas' | 'overview' | 'logs'; runId?: string },
  setup: Setup = {},
) {
  const places: ConsolePlace[] = [];
  const navigation = {
    href: (place: ConsolePlace) => {
      places.push(place);
      return `/#/${place.kind}`;
    },
    go: vi.fn(),
  };
  const fetch = fetchOf(setup);
  const Console = defineComponent({
    setup: () => () =>
      h(
        ScfdConsoleProvider,
        { client: createScfdClient({ fetch }), navigation, isOperator: true },
        {
          default: ({ session }: { session: ScfdConsole }) =>
            session.connected.value ? h(PipelinePanel, { pipelineId: 'pipeline-1', tab: 'overview', ...props }) : null,
        },
      ),
  });
  const wrapper = mount(Console, { attachTo: document.body });
  wrappers.push(wrapper);
  await vi.waitFor(() => expect(wrapper.find('h1').exists()).toBe(true));
  await flushPromises();
  return { wrapper, places, fetch };
}

describe('section page', () => {
  it('lays the stage cards out in their run order, with a back link above the page header', async () => {
    // `ConsoleLooks.browser.ts` measures the grid and the stage page's side column.
    const { wrapper, places } = await show({});
    await vi.waitFor(() => expect(wrapper.findAll('article')).toHaveLength(3));
    const grid = wrapper.get('[aria-label="Section pipelines"]');
    expect(grid.findAll('article').map((card) => card.attributes('aria-label'))).toEqual([
      'Post Preview Capture',
      'Post FollowUp Capture',
      'Post Content Processing',
    ]);
    expect(places).toContainEqual({ kind: 'source', id: 'source-1', tab: 'pipelines' });
    expect(wrapper.get('header').find('a').exists()).toBe(false);
  });

  it('shows why the schedules turned off and links the run that did it', async () => {
    const { wrapper, places } = await show({}, { autoOff: true });
    const detail = wrapper.get('[data-auto-off]');
    expect(detail.text()).toContain('Last run ended rate limited');
    expect(detail.get('a').text()).toBe('the run');
    expect(places).toContainEqual({ kind: 'pipeline', id: 'pipeline-1', run: 'run-1' });
  });
});

describe('a source this host has not loaded', () => {
  it('says so on the section page and disables each stage’s Run now with the reason', async () => {
    const { wrapper } = await show({}, { unloaded: true });
    await vi.waitFor(() => expect(wrapper.find('[data-source-unavailable]').exists()).toBe(true));
    await vi.waitFor(() => expect(wrapper.findAll('article')).toHaveLength(3));
    for (const card of wrapper.findAll('article')) {
      expect(card.text()).toContain('This host has not loaded the package that reads this source.');
      expect(card.get('footer button[aria-describedby]').attributes('disabled')).toBeDefined();
    }
  });
});

describe('stage page', () => {
  it('puts the stage card in its own column and draws the model on its model call', async () => {
    const { wrapper } = await show({ stage: 'postContentProcessing' });
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Stage"] article').exists()).toBe(true));
    await vi.waitFor(() => expect(wrapper.find('[data-operation="call-model"]').exists()).toBe(true));
    expect(wrapper.get('[data-operation="call-model"]').find('[data-step-brand]').exists()).toBe(true);
    expect(wrapper.get('[data-operation="load-capture"]').find('[data-step-brand]').exists()).toBe(false);
  });
});

describe('run history', () => {
  it('says the runs could not be read, never "none yet", and retries the read', async () => {
    let failing = true;
    const { wrapper, fetch } = await show({ tab: 'logs' }, { runsFail: () => failing });
    await vi.waitFor(() => expect(wrapper.find('[data-runs-failed]').exists()).toBe(true));
    const history = wrapper.get('[aria-label="Run history"]');
    expect(history.text()).toContain('The runs could not be loaded.');
    expect(history.text()).not.toContain('No matching runs.');
    expect(wrapper.get('[aria-label="Run monitor"]').text()).not.toContain('No runs yet.');

    failing = false;
    const reads = fetch.mock.calls.length;
    await history
      .findAll('button')
      .find((button) => button.text() === 'Retry')!
      .trigger('click');
    await vi.waitFor(() => expect(wrapper.find('[data-runs-failed]').exists()).toBe(false));
    expect(fetch.mock.calls.length).toBeGreaterThan(reads);
    await vi.waitFor(() =>
      expect(wrapper.get('[aria-label="Run history"]').find('[data-run-facts]').exists()).toBe(true),
    );
  });

  it('shows each run with when it ran, how long and what queued it', async () => {
    const { wrapper } = await show({ tab: 'logs' });
    await vi.waitFor(() => expect(wrapper.get('[aria-label="Run history"]').find('li').exists()).toBe(true));
    const row = wrapper.get('[aria-label="Run history"]').get('li');
    expect(row.get('[data-fact="ran"] time').attributes('datetime')).toBe(run.startedAtUtc);
    expect(row.get('[data-fact="duration"]').text()).toContain('4.0s');
    expect(row.get('[data-fact="trigger"]').text()).toContain('schedule');
  });

  it("names each run's stage pipeline by its initials, in full for a screen reader and in its tooltip", async () => {
    const { wrapper } = await show({ tab: 'logs' });
    await vi.waitFor(() => expect(wrapper.get('[aria-label="Run history"]').find('li').exists()).toBe(true));
    const stage = wrapper.get('[aria-label="Run history"] li [data-run-stage="postPreviewCapture"]');
    expect(stage.get('[aria-hidden="true"]').text()).toBe('PPC');
    expect(spokenText(stage.element)).toBe('Post Preview Capture');
    await stage.trigger('pointerenter');
    await vi.waitFor(() =>
      expect(document.body.querySelector('[role="tooltip"]')?.textContent).toBe('Post Preview Capture'),
    );
  });
});

describe('the stage filter of the run history', () => {
  const rows = (wrapper: ReturnType<typeof mount>) => wrapper.get('[aria-label="Run history"]').findAll('li').length;
  const picker = (wrapper: ReturnType<typeof mount>) =>
    wrapper.get('[aria-label="Run history"]').getComponent(ChoicePicker);

  it('is read from the address, so a reload keeps it, and is written back to it', async () => {
    window.history.replaceState(null, '', '/?stage=postContentProcessing');
    const { wrapper } = await show({ tab: 'logs' });
    await vi.waitFor(() => expect(wrapper.text()).toContain('No matching runs.'));
    expect(picker(wrapper).text()).toContain('Post Content Processing');

    picker(wrapper).vm.$emit('update:modelValue', 'postPreviewCapture');
    await vi.waitFor(() => expect(rows(wrapper)).toBe(1));
    expect(window.location.search).toBe('?stage=postPreviewCapture');
    picker(wrapper).vm.$emit('update:modelValue', 'all');
    await vi.waitFor(() => expect(window.location.search).toBe(''));
    expect(rows(wrapper)).toBe(1);
  });

  it('names a stage of the address the section has no run of, and reads an unknown one as none', async () => {
    window.history.replaceState(null, '', '/?stage=sweep');
    const { wrapper } = await show({ tab: 'logs' });
    await vi.waitFor(() => expect(wrapper.text()).toContain('No matching runs.'));
    expect(picker(wrapper).text()).toContain('Sweep');

    window.history.replaceState(null, '', '/?stage=nonsense');
    const other = await show({ tab: 'logs' });
    await vi.waitFor(() => expect(rows(other.wrapper)).toBe(1));
    expect(picker(other.wrapper).text()).toContain('All stages');
  });
});

describe('canvas', () => {
  it('says in the lane why its run failed, also when no step recorded it', async () => {
    const lastRun = { ...run, message: 'the worker stopped' };
    const { wrapper } = await show({ tab: 'canvas' }, { lastRun });
    const head = () => wrapper.get('[data-flow-lane="postPreviewCapture"] [data-flow-lane-head]').text();
    await vi.waitFor(() => expect(head()).toContain('The worker stopped'));
  });
});
