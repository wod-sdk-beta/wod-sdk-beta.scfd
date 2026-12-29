import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h } from 'vue';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import RunAuditPanel from '../src/admin/scfdConsole/RunAuditPanel.vue';
import type { ConsolePlace, ScfdConsole } from '../src/admin';
import type { RunModel } from '../src/contracts';
import type { RunAttemptModel, RunStepModel } from '../src/contracts/PipelineStagesModel';
import { createScfdClient } from '../src/kit';
import { FlowNodeMarks } from '../src/to-extract/presentation/display/flowCanvas';
import { hasIcon } from './Icons';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const run: RunModel = {
  id: 'run-1',
  pipelineId: 'pipeline-1',
  type: 'postFollowUpCapture',
  triggerType: 'schedule',
  status: 'completed',
  isAttentionNeeded: false,
  queuedAtUtc: '2026-11-10T08:10:00Z',
  startedAtUtc: '2026-11-10T08:12:00Z',
  finishedAtUtc: '2026-11-10T08:14:05Z',
  captured: 2,
  unchanged: 0,
  discovered: 0,
  failed: 0,
  pages: 0,
  requests: 3,
  bytes: 0,
};

/** Two work items: the first refused once and then fetched, the second fetched on its only attempt. */
const attempts: RunAttemptModel[] = [
  {
    workItemId: 'item-a',
    step: 'detail',
    target: 'https://rentals.example/flats/show-a',
    attempt: 2,
    startedAtUtc: '2026-11-10T08:13:00Z',
    finishedAtUtc: '2026-11-10T08:13:01.500Z',
    outcomeType: 'ok',
    httpStatus: 200,
    discovered: 0,
  },
  {
    workItemId: 'item-b',
    step: 'detail',
    target: 'https://rentals.example/flats/show-b',
    attempt: 1,
    startedAtUtc: '2026-11-10T08:12:30Z',
    finishedAtUtc: '2026-11-10T08:12:31Z',
    outcomeType: 'ok',
    httpStatus: 200,
    discovered: 0,
  },
  {
    workItemId: 'item-a',
    step: 'detail',
    target: 'https://rentals.example/flats/show-a',
    attempt: 1,
    startedAtUtc: '2026-11-10T08:12:00Z',
    finishedAtUtc: '2026-11-10T08:12:02Z',
    outcomeType: 'rateLimited',
    httpStatus: 429,
    message: 'Slow down',
    discovered: 0,
  },
];

/** What the server says of the run, its attempts and its steps, where a test needs more than the two items above. */
interface Answers {
  readonly status?: RunModel['status'];
  readonly rows?: readonly RunAttemptModel[];
  readonly steps?: readonly RunStepModel[];
}

function fetchOf({ status = run.status, rows = attempts, steps = [] }: Answers) {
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
        { id: 'pipeline-1', name: 'Rentals', status: 'active', contentSourceId: 'source-1', scope: {}, schedules: [] },
      ]);
    if (url.pathname === '/api/runs/run-1') return reply({ ...run, status });
    if (url.pathname === '/api/runs/run-1/audit') return reply(rows);
    if (url.pathname === '/api/runs/run-1/steps') return reply(steps);
    if (url.pathname === '/api/runs') return reply([{ ...run, status }]);
    return reply([]);
  });
}

async function showRunPage(answers: Answers = {}) {
  const places: ConsolePlace[] = [];
  const navigation = {
    href: (place: ConsolePlace) => {
      places.push(place);
      return `/#/${place.kind}`;
    },
    go: vi.fn(),
  };
  const Console = defineComponent({
    setup: () => () =>
      h(
        ScfdConsoleProvider,
        { client: createScfdClient({ fetch: fetchOf(answers) }), navigation },
        {
          default: ({ session }: { session: ScfdConsole }) =>
            session.connected.value ? h(RunAuditPanel, { contentSourceId: 'source-1', runId: 'run-1' }) : null,
        },
      ),
  });
  const wrapper = mount(Console, { attachTo: document.body });
  wrappers.push(wrapper);
  await vi.waitFor(() => expect(wrapper.find('[data-work-item]').exists()).toBe(true));
  return { wrapper, places };
}

describe('run page', () => {
  it('links back to the source Runs tab it was opened from', async () => {
    const { wrapper, places } = await showRunPage();
    const back = wrapper.findAll('a').find((link) => link.text() === 'Runs of Rentals');
    expect(back?.exists()).toBe(true);
    expect(places).toContainEqual({ kind: 'source', id: 'source-1', tab: 'runs' });
    expect(wrapper.text()).not.toContain('Back to pipelines');
  });

  it('shows when the run started, how long it took and what queued it, above the attempts', async () => {
    const { wrapper } = await showRunPage();
    const header = wrapper.get('header');
    expect(header.get('h1').text()).toBe('Post FollowUp Capture run');
    expect(header.get('[data-fact="ran"] time').attributes('datetime')).toBe(run.startedAtUtc);
    expect(header.get('[data-fact="duration"]').text()).toContain('2m 5s');
    expect(header.get('[data-fact="trigger"]').text()).toContain('schedule');
    expect(header.get('[data-fact="requests"]').text()).toContain('3');
  });

  it('opens this run on the canvas of its stage', async () => {
    const { wrapper, places } = await showRunPage();
    expect(wrapper.get('header').text()).toContain('Show on the canvas');
    expect(places).toContainEqual({
      kind: 'pipeline',
      id: 'pipeline-1',
      stage: 'postFollowUpCapture',
      tab: 'canvas',
      canvasRuns: ['run-1'],
    });
  });

  it('lists one row per work item with its final attempt first and the earlier ones folded', async () => {
    const { wrapper } = await showRunPage();
    const section = wrapper.get('[aria-label="Step attempts"]');
    expect(section.find('table').exists()).toBe(false);
    const [first, second] = section.findAll('[data-work-item]');
    expect(first!.attributes('data-work-item')).toBe('item-a');
    expect(first!.text()).toContain('show-a');
    expect(first!.text()).toContain('final attempt 2');
    expect(first!.text()).toContain('HTTP 200');
    expect(first!.text()).toContain('1.5s');
    const folded = first!.get('details[data-previous-attempts]');
    expect(folded.attributes('open')).toBeUndefined();
    expect(folded.get('summary').text()).toBe('Previous attempts · 1');
    expect(folded.text()).toContain('rate limited');
    expect(folded.text()).toContain('HTTP 429 · Slow down');
    expect(second!.attributes('data-work-item')).toBe('item-b');
    expect(second!.find('details').exists()).toBe(false);
    expect(second!.find('[data-final-attempt]').exists()).toBe(false);
  });

  it('opens the full target in a new tab, safely', async () => {
    const { wrapper } = await showRunPage();
    const target = wrapper
      .get('[data-work-item="item-a"]')
      .findAll('a')
      .find((link) => link.text() === 'https://rentals.example/flats/show-a');
    expect(target?.attributes('target')).toBe('_blank');
    expect(target?.attributes('rel')).toBe('noopener noreferrer');
  });

  /** One step of the run as the server sums it. */
  const totalOf = (key: string, fields: Partial<RunStepModel> = {}): RunStepModel => ({
    key,
    completed: 0,
    failed: 0,
    skipped: 0,
    running: 0,
    interrupted: 0,
    elapsed: 'PT0S',
    startedAtUtc: '2026-11-10T08:12:00Z',
    ...fields,
  });
  /** The row of each step in the totals: its state, then its figures. */
  const totalRows = (wrapper: ReturnType<typeof mount>) =>
    wrapper
      .get('[aria-label="Step totals"]')
      .findAll('li')
      .map((row) => [
        row.get('[data-step-total]').text(),
        row.get('[data-variant]').text(),
        ...row.findAll('dl > div').map((figure) => figure.text()),
      ]);

  it('sums what each step did over the whole run, above the attempts it still lists', async () => {
    const steps = [
      totalOf('fetch', { completed: 1240, failed: 1, elapsed: 'PT1M4.5S', output: 1240 }),
      totalOf('save-capture', { completed: 1, failed: 2, elapsed: 'PT0.4S' }),
    ];
    const { wrapper } = await showRunPage({ steps });
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Step totals"]').exists()).toBe(true));
    expect(totalRows(wrapper)).toEqual([
      ['Fetch source', 'completed', 'Completed1,240', 'Failed1', 'Total time1m 5s', 'Output1,240'],
      ['Save capture', 'failed', 'Completed1', 'Failed2', 'Total time400 ms'],
    ]);
    const sections = wrapper.findAll('section').map((section) => section.attributes('aria-label'));
    expect(sections).toEqual(['Step totals', 'Step attempts']);
    expect(wrapper.findAll('[data-work-item]')).toHaveLength(2);
  });

  it('says which step a run at work is at, and none of a run that has ended', async () => {
    const steps = [totalOf('fetch', { completed: 3, running: 1, elapsed: 'PT3S' })];
    const { wrapper } = await showRunPage({ status: 'running', steps });
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Step totals"]').exists()).toBe(true));
    expect(totalRows(wrapper)).toEqual([['Fetch source', 'running', 'Completed3', 'Running1', 'Total time3.0 s']]);

    const ended = await showRunPage({ steps });
    await vi.waitFor(() => expect(ended.wrapper.find('[aria-label="Step totals"]').exists()).toBe(true));
    expect(totalRows(ended.wrapper)).toEqual([['Fetch source', 'completed', 'Completed3', 'Total time3.0 s']]);
  });

  it('marks an interrupted step of an attempt apart from a failed one, as the canvas does', async () => {
    const at = '2026-11-10T08:13:00Z';
    const operations = (['failed', 'interrupted'] as const).map((status, index) => ({
      key: ['fetch', 'save-capture'][index]!,
      startedAtUtc: at,
      finishedAtUtc: at,
      result: { status },
    }));
    const { wrapper } = await showRunPage({ rows: [{ ...attempts[0]!, operations }] });
    const step = (key: string) => wrapper.get(`[data-operation="${key}"]`).element;
    expect(hasIcon(wrapper, step('fetch'), FlowNodeMarks.failed)).toBe(true);
    expect(hasIcon(wrapper, step('save-capture'), FlowNodeMarks.failed)).toBe(false);
    expect(hasIcon(wrapper, step('save-capture'), FlowNodeMarks.interrupted)).toBe(true);
  });
});
