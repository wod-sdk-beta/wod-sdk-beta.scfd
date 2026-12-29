<script setup lang="ts">
import { ref } from 'vue';
import { RefreshCw } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { Size, Tone } from '@wod-sdk-beta/fe/foundation/styles';
import { Button, ButtonShape, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';

/** The round button beside a list's count that reads it again; it turns, and takes no click, until the read ends. */
defineOptions({ name: 'RefreshButton' });
const props = defineProps<{
  /** The button's name and tooltip: `Refresh posts`. */
  label: string;
  refresh: () => Promise<unknown>;
}>();

// `@wod-sdk-beta/fe/query`'s `useRefresh` needs TanStack, which this package does not take; the button waits here.
const isRefreshing = ref(false);
async function run() {
  isRefreshing.value = true;
  try {
    await props.refresh();
  } finally {
    isRefreshing.value = false;
  }
}
</script>

<template>
  <Tooltip :content="label">
    <Button
      :variant="ButtonVariant.Ghost"
      :tone="Tone.Neutral"
      :size="Size.Sm"
      :shape="ButtonShape.Circle"
      :aria-label="label"
      :is-disabled="isRefreshing"
      :aria-busy="isRefreshing || undefined"
      @click="run"
    >
      <Icon :icon="RefreshCw" :size="16" :class="isRefreshing && 'animate-spin motion-reduce:animate-none'" />
    </Button>
  </Tooltip>
</template>
