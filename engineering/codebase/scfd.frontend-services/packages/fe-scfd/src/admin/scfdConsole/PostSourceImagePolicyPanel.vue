<script setup lang="ts">
import { computed, ref, shallowRef, watch } from 'vue';
import { Button, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import { Card } from '@wow-two-beta/fe/presentation/display';
import type { PostSourceImagePolicy, PostSourceImagePreset } from '../../contracts/PostSourceImagePolicy';
import { failureText } from './FailureText';
import { useScfdConsole } from './ScfdConsole';
import ToggleTileGrid from './ToggleTileGrid.vue';
import { Padding, Size } from '@wow-two-beta/fe/foundation/styles';
import { ButtonType } from '@wow-two-beta/fe/foundation/dom';

/**
 * Configures the sizes the media worker generates for newly collected post photos and posters. Each size is an
 * outlined tile with its plain name and its code (`s1`…`s5`) as small muted text beside it; a failed load offers **Retry**.
 */
defineOptions({ name: 'PostSourceImagePolicyPanel' });
const session = useScfdConsole();
const presets: readonly { name: PostSourceImagePreset; label: string }[] = [
  { name: 's1', label: 'Thumbnail' },
  { name: 's2', label: 'Small card' },
  { name: 's3', label: 'Card' },
  { name: 's4', label: 'Wide card' },
  { name: 's5', label: 'Detail' },
];
const policy = shallowRef<PostSourceImagePolicy>();
const selection = ref<PostSourceImagePreset[]>([]);
const failure = ref('');
/** Whether `failure` is the policy failing to load, which a retry can answer. */
const loadFailed = ref(false);
/** Counts the loads asked for, so **Retry** runs the load again. */
const attempt = ref(0);
const status = ref('');
const saving = ref(false);
const canEdit = computed(() => session.canOperate.value && session.can('tenants:manage'));
const options = presets.map(({ name, label }) => ({ value: name, label, code: name }));
const isDirty = computed(() =>
  policy.value
    ? presets.some(({ name }) => selection.value.includes(name) !== policy.value?.postPresets.includes(name))
    : false,
);
let request: AbortController | undefined;

function apply(value: PostSourceImagePolicy) {
  policy.value = value;
  selection.value = [...value.postPresets];
}

/** Turns one size on or off, keeping the sizes in the order the list names them. */
function setPreset(value: string, on: boolean) {
  selection.value = presets
    .map(({ name }) => name)
    .filter((name) => (name === value ? on : selection.value.includes(name)));
}
function retry() {
  attempt.value += 1;
}

watch(
  [session.client, canEdit, attempt],
  async ([api, allowed], _before, onCleanup) => {
    const controller = new AbortController();
    request = controller;
    onCleanup(() => controller.abort());
    policy.value = undefined;
    failure.value = '';
    loadFailed.value = false;
    status.value = '';
    saving.value = false;
    if (!allowed || !api) return;
    if (!api.getPostSourceImagePolicy) {
      failure.value = 'This connection does not expose the media policy.';
      return;
    }
    const result = await api.getPostSourceImagePolicy(controller.signal);
    if (controller.signal.aborted) return;
    if (result.ok) apply(result.value);
    else {
      failure.value = failureText(result.failure) || 'The media policy could not be loaded.';
      loadFailed.value = true;
    }
  },
  { immediate: true },
);

async function save() {
  const api = session.client.value;
  const signal = request?.signal;
  if (!api?.savePostSourceImagePolicy || !signal || saving.value || !isDirty.value) return;
  saving.value = true;
  status.value = '';
  failure.value = '';
  const result = await api.savePostSourceImagePolicy(selection.value, signal);
  if (signal.aborted) return;
  saving.value = false;
  if (result.ok) {
    apply(result.value);
    status.value = 'Saved for newly collected posts.';
  } else failure.value = failureText(result.failure) || 'The media policy could not be saved.';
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
    <p v-else-if="!failure" role="status" class="text-sm text-muted-foreground">Loading media policy…</p>
    <div v-if="failure" class="mt-3 flex flex-wrap items-center gap-3">
      <p role="alert" class="text-sm text-destructive">{{ failure }}</p>
      <Button v-if="loadFailed" :variant="ButtonVariant.Outline" :size="Size.Sm" @click="retry">Retry</Button>
    </div>
  </Card>
</template>
