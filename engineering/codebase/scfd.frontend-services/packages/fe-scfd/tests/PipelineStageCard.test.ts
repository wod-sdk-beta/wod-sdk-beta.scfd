import { ref, shallowRef } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { RunModel } from '../src/contracts';
import type { PipelineStageModel } from '../src/contracts/PipelineStagesModel';
import type { ConsolePlace, ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import { runKindWords } from '../src/admin/scfdConsole/PipelineActivity';
import PipelineStageCard from '../src/admin/scfdConsole/PipelineStageCard.vue';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const run: RunModel = {
  id: 'run-1',
  pipelineId: 'pipeline-1',
  type: 'postFollowUpCapture',
  triggerType: 'manual',
  status: 'partial',
  isAttentionNeeded: false,
  queuedAtUtc: '2026-11-10T08:10:00Z',
  startedAtUtc: '2026-11-10T08:12:00Z',
  finishedAtUtc: '2026-11-10T08:12:16Z',
  captured: 3,
  unchanged: 0,
  discovered: 0,
  failed: 0,
  pages: 0,
  requests: 3,
  bytes: 0,
};

const followUp: PipelineStageModel = {
  type: 'postFollowUpCapture',
  isAvailable: true,
  options: { batchSize: 20 },
  pending: 12,
  failed: 3,
  runs: [run],
};

/** Mounts one card over a session that may or may not run stages; `startRun` answers the card's Run now. */
function show(
  stage: PipelineStageModel,
  { can = false, startRun = vi.fn(), save = vi.fn(), unavailableReason = '' } = {},
) {
  const places: ConsolePlace[] = [];
  session = {
    can: () => can,
    canOperate: ref(false),
    client: shallowRef({ startRun, pipelineStages: { save } }),
    pending: ref(false),
    writeStage: (write: (api: unknown, signal: AbortSignal) => unknown) =>
      write(session.client.value, new AbortController().signal),
    navigation: shallowRef({
      href: (place: ConsolePlace) => {
        places.push(place);
        return `/#/${place.kind}`;
      },
      go: vi.fn(),
    }),
  } as unknown as ScfdConsole;
  const wrapper = mount(PipelineStageCard, {
    props: { stage, pipelineId: 'pipeline-1', unavailableReason },
    attachTo: document.body,
  });
  wrappers.push(wrapper);
  return { wrapper, places };
}

describe('stage card', () => {
  it('names a stage of a newer server by its code, and still draws its runs', () => {
    const type = 'postImageTagging' as PipelineStageModel['type'];
    const { wrapper } = show({ ...followUp, type, runs: [{ ...run, type }] });
    expect(wrapper.text()).toContain('Post image tagging');
    expect(runKindWords(type)).toBe('post image tagging');
  });

  it('counts the queue and the failed items apart, the failed part only above 0', () => {
    expect(show(followUp).wrapper.get('[data-stage-queue]').text()).toBe('12 queued · 3 failed');
    expect(
      show({ ...followUp, failed: 0 })
        .wrapper.get('[data-stage-queue]')
        .text(),
    ).toBe('12 queued');
    expect(
      show({ ...followUp, failed: undefined })
        .wrapper.get('[data-stage-queue]')
        .text(),
    ).toBe('12 queued');
    const noBacklog: PipelineStageModel = {
      type: 'postFollowUpCapture',
      isAvailable: true,
      options: { batchSize: 20 },
      runs: [run],
    };
    expect(show(noBacklog).wrapper.find('[data-stage-queue]').exists()).toBe(false);
  });

  it('says how the latest run ended, when it ran, and links to it', () => {
    const { wrapper, places } = show(followUp);
    expect(wrapper.text()).toContain('partial');
    expect(wrapper.get('[data-run-facts]').text()).toContain('16.0s');
    expect(wrapper.get('[data-run-facts]').text()).toContain('run now');
    expect(wrapper.get('[data-fact="ran"] a').attributes('href')).toBe('/#/pipeline');
    expect(places).toContainEqual({ kind: 'pipeline', id: 'pipeline-1', stage: 'postFollowUpCapture', run: 'run-1' });
  });

  it('reads "No runs yet." for a stage that has not run', () => {
    expect(show({ ...followUp, runs: [] }).wrapper.text()).toContain('No runs yet.');
  });

  it('shows the model and the processor of a Post Content Processing stage', () => {
    const { wrapper } = show({
      type: 'postContentProcessing',
      isAvailable: true,
      options: { batchSize: 10, processor: 'rental-terms@2', model: 'claude-haiku-5-5', promptVersion: 3 },
      runs: [],
      processorKeys: ['rental-terms@2'],
      processorLabels: { 'rental-terms@2': 'Rental terms' },
    });
    const row = wrapper.get('[data-stage-model]');
    expect(row.find('[role="img"]').exists()).toBe(true);
    expect(row.text()).toContain('Claude Haiku 5.5');
    expect(row.get('[data-stage-processor]').text()).toBe('rental terms');
  });

  it('keeps the actions at the card foot', () => {
    const { wrapper } = show(followUp, { can: true });
    const foot = wrapper.get('footer');
    expect(foot.find('[aria-label="Run post followup capture now"]').exists()).toBe(true);
    expect(foot.find('[aria-label="Disable post followup capture stage"]').exists()).toBe(true);
  });

  it('keeps the stored switch of an unavailable source flippable and disables Run now with the reason', async () => {
    const reason = 'This host has not loaded the package that reads this source. Collected posts stay readable.';
    const startRun = vi.fn();
    const save = vi.fn(async () => ({ ok: true, value: true }));
    const stored: PipelineStageModel = { ...followUp, isAvailable: false, runs: [] };
    const { wrapper } = show(stored, { can: true, startRun, save, unavailableReason: reason });

    const runNow = wrapper.get('[aria-label="Run post followup capture now"]');
    expect(runNow.attributes('disabled')).toBeDefined();
    expect(document.getElementById(runNow.attributes('aria-describedby')!)!.textContent!.trim()).toBe(reason);
    expect(wrapper.text()).not.toContain('not available on this server');

    const disable = wrapper.get('[aria-label="Disable post followup capture stage"]');
    expect(disable.attributes('disabled')).toBeUndefined();
    await disable.trigger('click');
    await flushPromises();
    expect(save).toHaveBeenCalledOnce();
    expect(startRun).not.toHaveBeenCalled();
  });

  it("shows the server's own reason when a run is refused", async () => {
    const failure = ApiFailureFactory.create(
      'http',
      { status: 409, headers: new Headers() },
      { title: 'Refused', status: 409, detail: 'Enable this source first' },
    );
    const startRun = vi.fn(async () => ({ ok: false, failure }));
    const { wrapper } = show({ ...followUp, runs: [] }, { can: true, startRun });
    await wrapper.get('[aria-label="Run post followup capture now"]').trigger('click');
    await flushPromises();
    expect(wrapper.get('[role="alert"]').text()).toBe('Enable this source first');
  });
});
