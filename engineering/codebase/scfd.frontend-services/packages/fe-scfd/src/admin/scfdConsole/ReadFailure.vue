<script setup lang="ts">
import { computed, ref } from 'vue';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { consoleTexts } from './ConsoleLanguage';
import { ReadState } from './ReadState';

/** One failed read, with **Retry**; it draws nothing while the read is loading or good. */
defineOptions({ name: 'ReadFailure' });
const props = defineProps<{
  /** What was read, as the sentence's subject: `The pipelines`. */
  what: string;
  state: ReadState;
  /** Why the server refused the read, when a person can act on it. */
  reason?: string;
  retry: () => unknown;
}>();

const words = computed(() => {
  if (props.state === ReadState.Unavailable) return consoleTexts().shared.notLoaded(props.what);
  if (props.state === ReadState.Stale) return consoleTexts().shared.notRefreshed(props.what);
  return undefined;
});
const retrying = ref(false);

async function again() {
  retrying.value = true;
  try {
    await props.retry();
  } finally {
    retrying.value = false;
  }
}
</script>

<template>
  <!-- Phrasing content only, so it also fits inside a paragraph. -->
  <span v-if="words" class="flex flex-wrap items-center gap-x-3 gap-y-2 text-sm text-muted-foreground">
    <span role="alert">{{ [words, props.reason].filter(Boolean).join(' ') }}</span>
    <Button
      :variant="ButtonVariant.Outline"
      :size="Size.Sm"
      :is-disabled="retrying"
      v-bind="{ 'aria-label': consoleTexts().shared.retryOf(props.what) }"
      @click="again"
    >
      {{ consoleTexts().shared.retry }}
    </Button>
  </span>
</template>
