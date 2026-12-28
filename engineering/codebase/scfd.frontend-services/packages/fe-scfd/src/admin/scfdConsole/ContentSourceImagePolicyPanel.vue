<script setup lang="ts">
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue';
import { Button } from '@wod-sdk-beta/fe/presentation/actions';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { ScfdScopeConstants } from '../../contracts';
import type {
  ContentSourceImagePolicyModel,
  ContentSourceImagePreset,
} from '../../contracts/ContentSourceImagePolicyModel';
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
const presets: readonly { name: ContentSourceImagePreset; label: string }[] = [
  { name: 's1', label: 'Thumbnail' },
  { name: 's2', label: 'Small card' },
  { name: 's3', label: 'Card' },
  { name: 's4', label: 'Wide card' },
  { name: 's5', label: 'Detail' },
];
const policy = shallowRef<ContentSourceImagePolicyModel>();
const selection = ref<ContentSourceImagePreset[]>([]);
const failure = ref('');
const loadState = ref<ReadState>(ReadState.Loading);
const status = ref('');
const saving = ref(false);
const canEdit = computed(() => session.canOperate.value && session.can(ScfdScopeConstants.tenantsManage));
const options = presets.map(({ name, label }) => ({ value: name, label, code: name }));
const isDirty = computed(() =>
  policy.value
    ? presets.some(({ name }) => selection.value.includes(name) !== policy.value?.postPresets.includes(name))
    : false,
);
let request: AbortController | undefined;

function apply(value: ContentSourceImagePolicyModel) {
  policy.value = value;
  selection.value = [...value.postPresets];
}

/** Turns one size on or off, keeping the sizes in the order the list names them. */
function setPreset(value: string, on: boolean) {
  selection.value = presets
    .map(({ name }) => name)
    .filter((name) => (name === value ? on : selection.value.includes(name)));
}
async function load() {
  request?.abort();
  const controller = new AbortController();
  request = controller;
  policy.value = undefined;
  failure.value = '';
  loadState.value = ReadState.Loading;
  status.value = '';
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
  status.value = '';
  failure.value = '';
  const deadline = writeDeadline();
  const result = await api.saveContentSourceImagePolicy(selection.value, AbortSignal.any([signal, deadline]));
  if (signal.aborted) return;
  if (result.ok) {
    apply(result.value);
    status.value = 'Saved for newly collected posts.';
    saving.value = false;
    return;
  }
  const unanswered = isUnansweredWrite(result.failure, deadline);
  failure.value = failureText(unanswered ? UnansweredWrite : result.failure) || 'The media policy could not be saved.';
  // The save may have landed: the stored sizes are read again before the next save, and the choice on screen stays.
  const stored = unanswered ? await api.getContentSourceImagePolicy(timed(signal)) : undefined;
  if (signal.aborted) return;
  if (stored?.ok) policy.value = stored.value;
  saving.value = false;
}
</script>

<template>
  <Card :padding="Padding.Xl" class="max-w-2xl">
    <p v-if="!canEdit" class="text-sm text-muted-foreground">Only SCFD operators can change this policy.</p>
    <form v-else-if="policy" class="space-y-5" @submit.prevent="save">
      <p v-if="!policy.hasFilesConfigured" role="status" class="text-sm text-muted-foreground">
        The Files connection is off. The saved sizes will apply when it is enabled.
      </p>
      <fieldset :disabled="saving">
        <legend class="font-semibold">Post image sizes</legend>
        <p class="mt-1 text-sm text-muted-foreground">
          Generate one WebP per selected size for new post images. Files keeps the original and skips sizes wider than
          it.
        </p>
        <ToggleTileGrid
          class="mt-4"
          :options="options"
          :model-value="selection"
          :columns="2"
          :is-disabled="saving"
          v-bind="{ 'aria-label': 'Post image sizes' }"
          @toggle="setPreset"
        />
      </fieldset>
      <p class="text-sm text-muted-foreground">Source branding keeps its original size.</p>
      <div class="flex flex-wrap items-center gap-3">
        <Button :type="ButtonType.Submit" :is-disabled="!isDirty || saving" :is-loading="saving">Save sizes</Button>
        <p v-if="status" role="status" class="text-sm text-muted-foreground">{{ status }}</p>
      </div>
    </form>
    <p v-else-if="loadState === ReadState.Loading" role="status" class="text-sm text-muted-foreground">
      Loading media policy…
    </p>
    <ReadFailure v-else what="The media policy" :state="loadState" :reason="failure" :retry="load" />
    <p v-if="policy && failure" role="alert" class="mt-3 text-sm text-destructive">{{ failure }}</p>
  </Card>
</template>
