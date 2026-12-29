import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import PipelineStageSettings from '../src/admin/scfdConsole/PipelineStageSettings.vue';
import type { PipelineStageModel } from '../src/contracts/PipelineStagesModel';
import { StageLimits } from './StageLimits';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const stage: PipelineStageModel = {
  type: 'postPreviewCapture',
  isAvailable: true,
  options: { batchSize: 5 },
  limits: StageLimits.postPreviewCapture,
  runs: [],
};

describe('stage settings', () => {
  it("shows the server's own reason when a save is refused", async () => {
    const failure = ApiFailureFactory.create(
      'http',
      { status: 409, headers: new Headers() },
      { title: 'Refused', status: 409, detail: 'Enable this source first' },
    );
    session = {
      client: shallowRef({ pipelineStages: { save: vi.fn(async () => ({ ok: false, failure })) } }),
      canOperate: ref(true),
      writeStage: (write: (api: unknown, signal: AbortSignal) => unknown) =>
        write(session.client.value, new AbortController().signal),
    } as unknown as ScfdConsole;
    const wrapper = mount(PipelineStageSettings, {
      props: { pipelineId: 'pipeline-1', stage },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await wrapper.get('button[aria-label="Schedule for Post Preview Capture"]').trigger('click');
    const dialog = await vi.waitFor(() => new DOMWrapper(document.body).get('[role="dialog"]'));
    await dialog.get('form').trigger('submit');
    await flushPromises();
    expect(dialog.get('[role="alert"]').text()).toBe('Enable this source first');
  });

  it('holds the interval, the gap and the parallel fetches to the limits the server publishes', async () => {
    const save = vi.fn();
    session = {
      client: shallowRef({ pipelineStages: { save } }),
      canOperate: ref(true),
    } as unknown as ScfdConsole;
    const wrapper = mount(PipelineStageSettings, {
      props: {
        pipelineId: 'pipeline-1',
        stage: {
          ...stage,
          type: 'postFollowUpCapture',
          options: { batchSize: 5, gapMs: 900, parallel: 2 },
          limits: { ...StageLimits.postFollowUpCapture, minIntervalSeconds: 40, maxGapMs: 800, maxParallel: 3 },
          schedule: {
            id: 'schedule',
            type: 'postFollowUpCapture',
            modeType: 'interval',
            every: 'PT60S',
            timeZone: 'Asia/Tashkent',
            isEnabled: true,
          },
        },
      },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await wrapper.get('button[aria-label="Schedule for Post FollowUp Capture"]').trigger('click');
    const dialog = await vi.waitFor(() => new DOMWrapper(document.body).get('[role="dialog"]'));
    expect(dialog.find('input[type="number"][min="40"]').exists()).toBe(true);
    expect(dialog.find('input[type="number"][max="3"]').exists()).toBe(true);
    await dialog.get('form').trigger('submit');
    await flushPromises();
    expect(dialog.get('[role="alert"]').text()).toContain('800');
    expect(save).not.toHaveBeenCalled();
  });
});
