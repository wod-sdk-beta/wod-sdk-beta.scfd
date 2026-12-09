import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import PipelineStageSettings from '../src/admin/scfdConsole/PipelineStageSettings.vue';
import ChoicePicker from '../src/admin/scfdConsole/ChoicePicker.vue';
import PostSourceSettingsTab from '../src/admin/scfdConsole/PostSourceSettingsTab.vue';
import type {
  ModelProcessingModeType,
  PipelineStageModel,
  PipelineStageOptions,
  PostSourceOverviewModel,
  PostSourceUpdate,
} from '../src/contracts';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const wrappers: VueWrapper[] = [];
const isAiAllowed = ref<boolean>();
const modelProcessing = ref<ModelProcessingModeType>();
const hasPostSourceScope = ref(true);
const saveStage = vi.fn(async () => ({ ok: true, value: true }));
const source: PostSourceOverviewModel = {
  postSourceId: 'olx',
  name: 'OLX Uzbekistan',
  key: 'www_olx_uz',
  type: 'web',
  url: 'https://www.olx.uz/',
  readMethod: 'page',
  status: 'healthy',
  postSourceStatus: 'active',
  newPostsDaily: [],
  sections: [],
  health: { hostKey: 'www.olx.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};

beforeEach(() => {
  isAiAllowed.value = false;
  modelProcessing.value = undefined;
  hasPostSourceScope.value = true;
  saveStage.mockClear();
  session = {
    client: shallowRef({ pipelineStages: { save: saveStage } }),
    canOperate: ref(true),
    can: (scope: string) => scope === 'sources:manage' && hasPostSourceScope.value,
    pending: ref(false),
    publishers: ref([]),
    capabilities: shallowRef({}),
    capabilityErrors: shallowRef({}),
    pipelines: ref([]),
    sectionsOf: () => [],
    canCapture: () => false,
    postSourceOf: () => ({
      isAiAllowed: isAiAllowed.value,
      modelProcessingModeType: modelProcessing.value,
      status: 'active',
    }),
    updatePostSource: vi.fn(async (_postSourceId: string, update: PostSourceUpdate) => {
      modelProcessing.value = update.modelProcessingModeType;
      isAiAllowed.value =
        update.modelProcessingModeType === undefined ? undefined : update.modelProcessingModeType !== 'off';
      return true;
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
    );
    expect(session.updatePostSource).not.toHaveBeenCalled();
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
    );
  });
});

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

function mountPostSourceSettings() {
  const wrapper = mount(PostSourceSettingsTab, { props: { source } });
  wrappers.push(wrapper);
  return wrapper;
}

const modelPicker = '[aria-label="Model processing for OLX Uzbekistan"]';

function picker(settings: VueWrapper) {
  return settings
    .findAllComponents(ChoicePicker)
    .find((candidate) => (candidate.props() as { label: string }).label === 'Model processing for OLX Uzbekistan')!;
}

function shown(settings: VueWrapper) {
  return picker(settings).props() as { modelValue: string; isDisabled: boolean };
}

describe('source model processing settings', () => {
  it('saves off, manual and automatic independently of source and section schedules', async () => {
    modelProcessing.value = 'off';
    const settings = mountPostSourceSettings();
    expect(shown(settings).modelValue).toBe('off');
    expect(settings.text()).toContain('Nothing from this source is sent to a model');

    picker(settings).vm.$emit('update:modelValue', 'manual');
    await flushPromises();
    expect(session.updatePostSource).toHaveBeenNthCalledWith(1, 'olx', { modelProcessingModeType: 'manual' });
    expect(shown(settings).modelValue).toBe('manual');
    expect(settings.text()).toContain('operator runs that name its posts or list this source');

    picker(settings).vm.$emit('update:modelValue', 'auto');
    await flushPromises();
    expect(session.updatePostSource).toHaveBeenNthCalledWith(2, 'olx', { modelProcessingModeType: 'auto' });
    expect(shown(settings).modelValue).toBe('auto');
  });

  it('reads an older host that reports only isAiAllowed as automatic or off', () => {
    isAiAllowed.value = true;
    expect(shown(mountPostSourceSettings()).modelValue).toBe('auto');
    isAiAllowed.value = false;
    expect(shown(mountPostSourceSettings()).modelValue).toBe('off');
  });

  it('waits for a known setting and requires source management access', () => {
    isAiAllowed.value = undefined;
    const settings = mountPostSourceSettings();
    expect(shown(settings).isDisabled).toBe(true);
    expect(session.updatePostSource).not.toHaveBeenCalled();

    hasPostSourceScope.value = false;
    expect(mountPostSourceSettings().find(modelPicker).exists()).toBe(false);
  });
});
