<script setup lang="ts">
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue';
import { Button } from '@wod-sdk-beta/fe/presentation/actions';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { ScfdScopeConstants } from '../../contracts';
import type {
  ContentSourceImagePolicyModel,
  ContentSourceImagePreset,
} from '../../contracts/ContentSourceImagePolicyModel';
import { consoleTexts } from './ConsoleLanguage';
import { isUnansweredWrite, timed, UnansweredWrite, writeDeadline } from './ConsoleRead';
import { failureText } from './FailureText';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';
import ToggleTileGrid from './ToggleTileGrid.vue';
import { Padding } from '@wod-sdk-beta/fe/foundation/styles';
import { ButtonType } from '@wod-sdk-beta/fe/foundation/dom';

/** Configures the sizes the media worker generates for new post photos and posters; a failed load offers **Retry**. */
defineOptions({ name: 'ContentSourceImagePolicyPanel' });
const session = useScfdConsole();
const texts = computed(() => consoleTexts().sources);
const presets: readonly ContentSourceImagePreset[] = ['s1', 's2', 's3', 's4', 's5'];
const policy = shallowRef<ContentSourceImagePolicyModel>();
const selection = ref<ContentSourceImagePreset[]>([]);
const failure = ref('');
const loadState = ref<ReadState>(ReadState.Loading);
const isSaved = ref(false);
const saving = ref(false);
const canEdit = computed(() => session.canOperate.value && session.can(ScfdScopeConstants.tenantsManage));
const options = computed(() =>
  presets.map((name) => ({ value: name, label: texts.value.imagePolicy.presets[name], code: name })),
);
const isDirty = computed(() =>
  policy.value
    ? presets.some((name) => selection.value.includes(name) !== policy.value?.postPresets.includes(name))
    : false,
);
let request: AbortController | undefined;

function apply(value: ContentSourceImagePolicyModel) {
  policy.value = value;
  selection.value = [...value.postPresets];
}

/** Turns one size on or off, keeping the sizes in the order the list names them. */
function setPreset(value: string, on: boolean) {
  selection.value = presets.filter((name) => (name === value ? on : selection.value.includes(name)));
}
async function load() {
  request?.abort();
  const controller = new AbortController();
  request = controller;
  policy.value = undefined;
  failure.value = '';
  loadState.value = ReadState.Loading;
  isSaved.value = false;
  saving.value = false;
  const api = session.client.value;
  if (!canEdit.value || !api) return;
  const result = await api.getContentSourceImagePolicy(timed(controller.signal));
  if (controller.signal.aborted) return;
  loadState.value = result.ok ? ReadState.Ready : ReadState.Unavailable;
  if (result.ok) apply(result.value);
  else failure.value = failureText(result.failure);
}
watch([session.client, canEdit], load, { immediate: true });
onScopeDispose(() => request?.abort());

async function save() {
  const api = session.client.value;
  const signal = request?.signal;
  if (!api || !signal || saving.value || !isDirty.value) return;
  saving.value = true;
  isSaved.value = false;
  failure.value = '';
  const deadline = writeDeadline();
  const result = await api.saveContentSourceImagePolicy(selection.value, AbortSignal.any([signal, deadline]));
  if (signal.aborted) return;
  if (result.ok) {
    apply(result.value);
    isSaved.value = true;
    saving.value = false;
    return;
  }
  const unanswered = isUnansweredWrite(result.failure, deadline);
  failure.value = failureText(unanswered ? UnansweredWrite : result.failure) || texts.value.imagePolicy.notSaved;
  // The save may have landed: the stored sizes are read again before the next save, and the choice on screen stays.
  const stored = unanswered ? await api.getContentSourceImagePolicy(timed(signal)) : undefined;
  if (signal.aborted) return;
  if (stored?.ok) policy.value = stored.value;
  saving.value = false;
}
</script>

<template>
  <Card :padding="Padding.Xl" class="max-w-2xl">
    <p v-if="!canEdit" class="text-sm text-muted-foreground">{{ texts.imagePolicy.denied }}</p>
    <form v-else-if="policy" class="space-y-5" @submit.prevent="save">
      <p v-if="!policy.hasFilesConfigured" role="status" class="text-sm text-muted-foreground">
        {{ texts.imagePolicy.filesOff }}
      </p>
      <fieldset :disabled="saving">
        <legend class="font-semibold">{{ texts.imagePolicy.sizes }}</legend>
        <p class="mt-1 text-sm text-muted-foreground">
          {{ texts.imagePolicy.sizesDescription }}
        </p>
        <ToggleTileGrid
          class="mt-4"
          :options="options"
          :model-value="selection"
          :columns="2"
          :is-disabled="saving"
          v-bind="{ 'aria-label': texts.imagePolicy.sizes }"
          @toggle="setPreset"
        />
      </fieldset>
      <p class="text-sm text-muted-foreground">{{ texts.imagePolicy.branding }}</p>
      <div class="flex flex-wrap items-center gap-3">
        <Button :type="ButtonType.Submit" :is-disabled="!isDirty || saving" :is-loading="saving">
          {{ texts.imagePolicy.save }}
        </Button>
        <p v-if="isSaved" role="status" class="text-sm text-muted-foreground">{{ texts.imagePolicy.saved }}</p>
      </div>
    </form>
    <p v-else-if="loadState === ReadState.Loading" role="status" class="text-sm text-muted-foreground">
      {{ texts.imagePolicy.loading }}
    </p>
    <ReadFailure v-else :what="texts.read.imagePolicy" :state="loadState" :reason="failure" :retry="load" />
    <p v-if="policy && failure" role="alert" class="mt-3 text-sm text-destructive">{{ failure }}</p>
  </Card>
</template>
