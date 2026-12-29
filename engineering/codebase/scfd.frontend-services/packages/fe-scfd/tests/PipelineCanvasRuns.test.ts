import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, ref } from 'vue';
import type { ConsolePlace, ScfdConsole } from '../src/admin';
import PipelinePanel from '../src/admin/scfdConsole/PipelinePanel.vue';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import type { RunModel } from '../src/contracts';
import type { PipelineStageKind, PipelineStageModel, RunStepModel } from '../src/contracts/PipelineStagesModel';
import { createScfdClient } from '../src/kit';
import { StageLimits } from './StageLimits';
import { loadViews } from './LoadedViews';

beforeAll(loadViews);

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const runOf = (id: string, day: number, rest: Partial<RunModel> = {}): RunModel => ({
  id,
  pipelineId: 'pipeline-1',
  type: 'postContentProcessing',
  triggerType: 'schedule',
  status: 'completed',
  isAttentionNeeded: false,
  queuedAtUtc: `2026-11-${day}T08:00:00Z`,
  startedAtUtc: `2026-11-${day}T08:00:00Z`,
  finishedAtUtc: `2026-11-${day}T08:01:00Z`,
  captured: day,
  unchanged: 0,
  discovered: 0,
  failed: 0,
  pages: 0,
  requests: 0,
  bytes: 0,
  ...rest,
});

const latest = runOf('latest', 20);
const earlier = runOf('earlier', 19, { status: 'partial' });
/** A run older than those the console has loaded. */
const oldest = runOf('oldest', 11);
const preview = runOf('preview', 18, { type: 'postPreviewCapture' });

const stages: PipelineStageModel[] = [
  {
    type: 'postPreviewCapture',
    isAvailable: true,
    limits: StageLimits.postPreviewCapture,
    options: { batchSize: 5 },
    runs: [],
    operationKeys: ['fetch'],
  },
  {
    type: 'postContentProcessing',
    isAvailable: true,
    limits: StageLimits.postContentProcessing,
    options: { batchSize: 10 },
    runs: [],
    operationKeys: ['load-capture', 'save-result'],
  },
];

const totalOf = (completed: number): RunStepModel => ({
  key: 'load-capture',
  completed,
  failed: 0,
  skipped: 0,
  running: 0,
  interrupted: 0,
  elapsed: 'PT2S',
  startedAtUtc: '2026-11-20T08:00:00Z',
  input: completed,
  output: completed,
});

interface Setup {
  readonly runs?: readonly RunModel[];
  readonly isOperator?: boolean;
  /** Whether the host app gives the console's places an address. */
  readonly hasNavigation?: boolean;
}

/** Shows a pipeline's canvas over a server with these runs; the host app's address follows every navigation. */
async function show(props: { stage?: PipelineStageKind; canvasRuns?: string[] } = {}, setup: Setup = {}) {
  const { runs = [latest, earlier, preview], isOperator = true, hasNavigation = true } = setup;
  const rows = new Map([...runs, latest, oldest].map((run) => [run.id, run]));
  const cancels: string[] = [];
  const reads: string[] = [];
  const fetch = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const { pathname } = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
    const method = init?.method ?? (input instanceof Request ? input.method : 'GET');
    reads.push(`${method} ${pathname}`);
    const reply = (data: unknown) => Response.json({ data });
    const [, id, part] = /^\/api\/runs\/([^/]+)(?:\/(\w+))?$/.exec(pathname) ?? [];
    if (id && part === 'cancel') {
      cancels.push(id);
      rows.set(id, { ...rows.get(id)!, status: 'cancelled', finishedAtUtc: '2026-11-20T08:05:00Z' });
      return reply(rows.get(id));
    }
    if (id && part === 'steps') return reply([totalOf(rows.get(id)!.captured)]);
    if (id && part === 'audit') {
      return reply(
        ['a', 'b'].map((item) => ({
          workItemId: item,
          step: 'content',
          target: item,
          attempt: 1,
          startedAtUtc: '2026-11-20T08:00:00Z',
          finishedAtUtc: '2026-11-20T08:00:01Z',
          discovered: 0,
          operations: [],
        })),
      );
    }
    if (id) {
      return rows.has(id) ? reply(rows.get(id)) : Response.json({ title: 'Not found', status: 404 }, { status: 404 });
    }
    if (pathname === '/api/content-sources') {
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
    }
    if (pathname === '/api/pipelines') {
      return reply([
        { id: 'pipeline-1', name: 'Rentals', status: 'active', contentSourceId: 'source-1', scope: {}, schedules: [] },
      ]);
    }
    if (pathname === '/api/pipelines/pipeline-1/stages') return reply(stages);
    if (pathname === '/api/runs') return reply(runs.map((run) => rows.get(run.id)));
    return reply([]);
  });
  const canvasRuns = ref<readonly string[]>(props.canvasRuns ?? []);
  const go = vi.fn((place: ConsolePlace) => {
    if ('canvasRuns' in place) canvasRuns.value = place.canvasRuns ?? [];
  });
  let refresh = async (): Promise<unknown> => undefined;
  const navigation = hasNavigation ? { href: (place: ConsolePlace) => `/#/${JSON.stringify(place)}`, go } : undefined;
  const Console = defineComponent({
    setup: () => () =>
      h(
        ScfdConsoleProvider,
        { client: createScfdClient({ fetch }), isOperator, ...(navigation ? { navigation } : {}) },
        {
          default: ({ session }: { session: ScfdConsole }) => {
            refresh = async () => session.refresh();
            return session.connected.value
              ? h(PipelinePanel, { pipelineId: 'pipeline-1', tab: 'canvas', ...props, canvasRuns: canvasRuns.value })
              : null;
          },
        },
      ),
  });
  const wrapper = mount(Console, { attachTo: document.body });
  wrappers.push(wrapper);
  await vi.waitFor(() => expect(wrapper.find('[data-flow-node]').exists()).toBe(true), { timeout: 5000 });
  await flushPromises();
  return { wrapper, go, cancels, reads, refresh: () => refresh() };
}

type Shown = Awaited<ReturnType<typeof show>>['wrapper'];
const laneOf = (wrapper: Shown, stage = 'postContentProcessing') => wrapper.get(`[data-flow-lane="${stage}"]`);
/** The badge of the first step, which counts what the shown run did. */
const badgeOf = (wrapper: Shown) =>
  wrapper.get('[data-flow-node="postContentProcessing:load-capture:1"]').attributes('aria-label');

/** Opens a run picker and returns its choices, as their first line reads. */
async function choicesOf(picker: ReturnType<Shown['get']>) {
  await picker.trigger('click');
  await flushPromises();
  await vi.waitFor(() => expect(document.body.querySelector('[role="option"]')).not.toBeNull());
  return [...document.body.querySelectorAll<HTMLElement>('[role="option"]')];
}

describe('the runs of a pipeline canvas', () => {
  it('offers the runs of a lane newest first, and follows the latest until one is chosen', async () => {
    const { wrapper, go } = await show();
    expect(badgeOf(wrapper)).toContain('20 in, 20 out');
    const options = await choicesOf(laneOf(wrapper).get('[data-run-picker]'));
    expect(options.map((option) => option.querySelector('[data-run-choice]')?.getAttribute('data-run-choice'))).toEqual(
      [undefined, 'latest', 'earlier'],
    );
    expect(options[0]!.textContent).toContain('Follow the latest run');
    expect(options[2]!.textContent).toContain('partial');
    expect(options[2]!.textContent).toContain('19');

    options[2]!.click();
    await vi.waitFor(() => expect(badgeOf(wrapper)).toContain('19 in, 19 out'));
    expect(go).toHaveBeenCalledExactlyOnceWith({
      kind: 'pipeline',
      id: 'pipeline-1',
      tab: 'canvas',
      canvasRuns: ['earlier'],
    });
    expect(laneOf(wrapper).get('[data-flow-lane-head]').text()).toContain('partial');
  });

  it('has no run to choose in a lane that ran once', async () => {
    const { wrapper } = await show();
    expect(laneOf(wrapper, 'postPreviewCapture').find('[data-run-picker]').exists()).toBe(false);
  });

  it('opens the runs of the address, also one that is not loaded, and goes back to the latest', async () => {
    const { wrapper, go } = await show({ canvasRuns: ['preview', 'oldest'] });
    await vi.waitFor(() => expect(badgeOf(wrapper)).toContain('11 in, 11 out'));
    const options = await choicesOf(laneOf(wrapper).get('[data-run-picker]'));
    expect(options.at(-1)!.querySelector('[data-run-choice="oldest"]')).not.toBeNull();
    options[0]!.click();
    await vi.waitFor(() => expect(badgeOf(wrapper)).toContain('20 in, 20 out'));
    expect(go).toHaveBeenLastCalledWith(expect.objectContaining({ canvasRuns: ['preview'] }));
  });

  it('keeps an earlier run open while newer ones push it out of the loaded ones', async () => {
    const runs = [earlier, preview];
    const { wrapper, reads, refresh } = await show({ canvasRuns: ['earlier'] }, { runs });
    await vi.waitFor(() => expect(badgeOf(wrapper)).toContain('19 in, 19 out'));
    runs.splice(0, 1, latest);
    await refresh();
    const options = await choicesOf(laneOf(wrapper).get('[data-run-picker]'));
    expect(options.map((option) => option.querySelector('[data-run-choice]')?.getAttribute('data-run-choice'))).toEqual(
      [undefined, 'latest', 'earlier'],
    );
    expect(badgeOf(wrapper)).toContain('19 in, 19 out');
    expect(reads).not.toContain('GET /api/runs/latest/steps');
  });

  it('keeps the choice without an address when the host app has none', async () => {
    const { wrapper } = await show({}, { hasNavigation: false });
    const options = await choicesOf(laneOf(wrapper).get('[data-run-picker]'));
    options[2]!.click();
    await vi.waitFor(() => expect(badgeOf(wrapper)).toContain('19 in, 19 out'));
  });

  it('says when the linked run is gone, shows the latest, and asks for it again only when told to', async () => {
    const { wrapper, reads } = await show({ canvasRuns: ['gone'] });
    await vi.waitFor(() => expect(wrapper.get('[data-canvas-notice]').text()).toContain('The linked run'));
    expect(badgeOf(wrapper)).toContain('20 in, 20 out');
    const asked = () => reads.filter((path) => path === 'GET /api/runs/gone').length;
    await flushPromises();
    expect(asked()).toBe(1);
    await wrapper.get('[data-canvas-notice] button').trigger('click');
    await flushPromises();
    expect(asked()).toBe(2);
  });

  it('lets a lost link go', async () => {
    const { wrapper } = await show({ canvasRuns: ['gone'] });
    await vi.waitFor(() => expect(wrapper.find('[data-canvas-notice]').exists()).toBe(true));
    await wrapper.findAll('[data-canvas-notice] button').at(-1)!.trigger('click');
    await vi.waitFor(() => expect(wrapper.find('[data-canvas-notice]').exists()).toBe(false));
  });
});

describe('a stage canvas', () => {
  it('starts on the whole run, the first choice beside the attempts', async () => {
    const { wrapper } = await show({ stage: 'postContentProcessing' });
    const [, attempts] = wrapper.get('[data-attempt-bar]').findAll('[role="combobox"]');
    expect(attempts!.text()).toContain('Whole run');
    expect(badgeOf(wrapper)).toContain('2.0 s, 20 in, 20 out');
    const options = await choicesOf(attempts!);
    expect(options[0]!.textContent).toContain('Whole run');
    options[1]!.click();
    await vi.waitFor(() => expect(badgeOf(wrapper)).not.toContain('20 in'));
  });
});

describe('Stop on a lane', () => {
  const working = runOf('working', 21, { status: 'running', finishedAtUtc: undefined });

  it('cancels the lane’s run after the question', async () => {
    const { wrapper, cancels } = await show({}, { runs: [working, latest, preview] });
    expect(wrapper.findAll('[data-stop-run]')).toHaveLength(1);
    await laneOf(wrapper).get('[data-stop-run]').trigger('click');
    await flushPromises();
    expect(cancels).toEqual([]);
    const question = document.body.querySelector('[role="alertdialog"]')!;
    expect(question.textContent).toContain('Stop the run of Post Content Processing?');
    [...question.querySelectorAll('button')].find((button) => button.textContent?.trim() === 'Stop')!.click();
    await vi.waitFor(() => expect(cancels).toEqual(['working']));
    await vi.waitFor(() => expect(laneOf(wrapper).find('[data-stop-run]').exists()).toBe(false), { timeout: 5000 });
    expect(laneOf(wrapper).get('[data-flow-lane-head]').text()).toContain('cancelled');
  });

  it('is not offered to a reader', async () => {
    const { wrapper } = await show({}, { runs: [working, latest], isOperator: false });
    expect(wrapper.find('[data-stop-run]').exists()).toBe(false);
  });
});
