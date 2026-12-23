import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import PipelineStageSettings from '../src/admin/scfdConsole/PipelineStageSettings.vue';
import ContentSourceSettingsTab from '../src/admin/scfdConsole/ContentSourceSettingsTab.vue';
import type {
  ModelProcessingModeType,
  PipelineStageModel,
  PipelineStageOptions,
  ContentSourceOverviewModel,
} from '../src/contracts';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const wrappers: VueWrapper[] = [];
const isAiAllowed = ref<boolean>();
const modelProcessing = ref<ModelProcessingModeType>();
const hasContentSourceScope = ref(true);
const saveStage = vi.fn(async () => ({ ok: true, value: true }));
const source: ContentSourceOverviewModel = {
  contentSourceId: 'olx',
  isAvailable: true,
  name: 'OLX Uzbekistan',
  key: 'www_olx_uz',
  platformInstanceType: 'other',
  url: 'https://www.olx.uz/',
  readMethod: 'page',
  status: 'healthy',
  contentSourceStatus: 'active',
  newPostsDaily: [],
  sections: [],
  health: { hostKey: 'www.olx.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};

beforeEach(() => {
  isAiAllowed.value = false;
  modelProcessing.value = undefined;
  hasContentSourceScope.value = true;
  saveStage.mockClear();
  session = {
    client: shallowRef({ pipelineStages: { save: saveStage } }),
    canOperate: ref(true),
    can: (scope: string) => scope === 'sources:manage' && hasContentSourceScope.value,
    pending: ref(false),
    writeStage: (write: (api: unknown, signal: AbortSignal) => unknown) =>
      write(session.client.value, new AbortController().signal),
    publisherOf: () => undefined,
    capabilities: shallowRef({}),
    capabilityErrors: shallowRef({}),
    pipelines: ref([]),
    sectionsOf: () => [],
    canCapture: () => false,
    contentSourceOf: () => ({
      isAiAllowed: isAiAllowed.value,
      modelProcessingModeType: modelProcessing.value,
      status: 'active',
    }),
  } as unknown as ScfdConsole;
});

async function openProcessSettings(
  options: PipelineStageOptions,
  processorLabels: Readonly<Record<string, string>> = { 'rental-terms@2': 'Extract OLX rental terms' },
) {
  const stage: PipelineStageModel = {
    type: 'postContentProcessing',
    isAvailable: true,
    options,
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

describe('stage model processing settings', () => {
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

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

function mountContentSourceSettings() {
  const wrapper = mount(ContentSourceSettingsTab, { props: { source } });
  wrappers.push(wrapper);
  return wrapper;
}

const modelFact = '[data-setting="model-processing"]';

function shown(settings: VueWrapper) {
  return settings.get(modelFact).text();
}

describe('source model processing settings', () => {
  it.each([
    ['off', 'Off', 'Nothing from this source is sent to a model'],
    ['manual', 'Manual', 'operator runs that name its posts or list this source'],
    ['auto', 'Automatic', 'New posts queue model processing'],
  ] as const)('reads %s as text with its note', (mode, words, note) => {
    modelProcessing.value = mode;
    const settings = mountContentSourceSettings();
    expect(shown(settings)).toBe(words);
    expect(settings.text()).toContain(note);
  });

  it('reads an older host that reports only isAiAllowed as automatic or off', () => {
    isAiAllowed.value = true;
    expect(shown(mountContentSourceSettings())).toBe('Automatic');
    isAiAllowed.value = false;
    expect(shown(mountContentSourceSettings())).toBe('Off');
  });

  it('reads "Unavailable" until the setting is known, and only with source management access', () => {
    isAiAllowed.value = undefined;
    expect(shown(mountContentSourceSettings())).toBe('Unavailable');

    hasContentSourceScope.value = false;
    expect(mountContentSourceSettings().find(modelFact).exists()).toBe(false);
  });
});
