import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import PipelineStageSettings from '../src/admin/scfdConsole/PipelineStageSettings.vue';
import type { PipelineStageModel, PipelineStageOptions } from '../src/contracts/PipelineStagesModel';
import { StageLimits } from './StageLimits';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: VueWrapper[] = [];
const saveStage = vi.fn(async () => ({ ok: true, value: true }));
beforeEach(() => saveStage.mockClear());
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

function processSession(saveStage: () => Promise<unknown>) {
  return {
    client: shallowRef({ pipelineStages: { save: saveStage } }),
    canOperate: ref(true),
    pending: ref(false),
    writeStage: (write: (api: unknown, signal: AbortSignal) => unknown) =>
      write(session.client.value, new AbortController().signal),
  } as unknown as ScfdConsole;
}

async function openProcessSettings(
  options: PipelineStageOptions,
  processorLabels: Readonly<Record<string, string>> = { 'rental-terms@2': 'Extract OLX rental terms' },
) {
  session = processSession(saveStage);
  const stage: PipelineStageModel = {
    type: 'postContentProcessing',
    isAvailable: true,
    options,
    limits: StageLimits.postContentProcessing,
    runs: [],
    processorKeys: ['saved-reading@1', 'rental-terms@1', 'rental-terms@2'],
    processorLabels,
  };
  const wrapper = mount(PipelineStageSettings, {
    props: { pipelineId: 'olx-rentals', stage },
    attachTo: document.body,
  });
  wrappers.push(wrapper);
  await wrapper.get('button[aria-label="Schedule for Post Content Processing"]').trigger('click');
  const body = new DOMWrapper(document.body);
  return vi.waitFor(() => body.get('[role="dialog"]'));
}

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

describe('Post Content Processing settings', () => {
  it('validates the model route and pins an integer prompt version when saving OLX rental terms', async () => {
    const dialog = await openProcessSettings({ batchSize: 10, processor: 'rental-terms@2' });
    expect(dialog.text()).toContain('Extract OLX rental terms');
    const form = dialog.get('form');
    const model = dialog.get('input[placeholder="provider/model"]');
    const prompt = dialog.get('input[type="number"][min="1"]');

    await model.setValue('missing-provider');
    await form.trigger('submit');
    expect(dialog.get('[role="alert"]').text()).toContain('provider/model');
    expect(saveStage).not.toHaveBeenCalled();

    await model.setValue('groq/openai/gpt-oss-20b');
    await prompt.setValue('1.5');
    await form.trigger('submit');
    expect(dialog.get('[role="alert"]').text()).toContain('whole prompt version');
    expect(saveStage).not.toHaveBeenCalled();

    await prompt.setValue('2');
    await form.trigger('submit');
    await flushPromises();
    expect(saveStage).toHaveBeenCalledExactlyOnceWith(
      'olx-rentals',
      expect.objectContaining({
        isEnabled: false,
        stage: {
          batchSize: 10,
          processor: 'rental-terms@2',
          model: 'groq/openai/gpt-oss-20b',
          promptVersion: 2,
        },
      }),
      expect.any(AbortSignal),
    );
  });

  it('names a processor by the label the server sends, never by one the console knows', async () => {
    const dialog = await openProcessSettings(
      { batchSize: 10, processor: 'saved-reading@1' },
      { 'saved-reading@1': 'Read the saved capture' },
    );
    expect(dialog.text()).toContain('Read the saved capture');
    expect(dialog.text()).not.toContain('Saved reading');
  });

  it('shows the key of a processor the server sends no label for', async () => {
    const dialog = await openProcessSettings({ batchSize: 10, processor: 'rental-terms@1' }, {});
    expect(dialog.text()).toContain('rental-terms@1');
    expect(dialog.text()).not.toContain('Rental terms');
  });

  it('omits model and prompt settings for the saved-reading processor', async () => {
    const dialog = await openProcessSettings({
      batchSize: 30,
      processor: 'saved-reading@1',
      model: 'groq/openai/gpt-oss-20b',
      promptVersion: 2,
    });
    expect(dialog.text()).not.toContain('Prompt version');
    expect(dialog.find('input[placeholder="provider/model"]').exists()).toBe(false);

    await dialog.get('form').trigger('submit');
    await flushPromises();
    expect(saveStage).toHaveBeenCalledExactlyOnceWith(
      'olx-rentals',
      expect.objectContaining({ stage: { batchSize: 30, processor: 'saved-reading@1' } }),
      expect.any(AbortSignal),
    );
  });
});
