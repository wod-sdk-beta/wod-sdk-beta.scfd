<script setup lang="ts">
import { computed } from 'vue';
import { Activity, Clock, Pause, SearchCheck } from 'lucide-vue-next';
import { Icon, type IconAdapter } from '@wod-sdk-beta/fe/foundation/icons';
import type { RunStatus } from '../../contracts';

/** Identifies an active run by its status, or a past run, which always shows the collection icon. */
defineOptions({ name: 'LastPostFollowUpCaptureIcon' });
const props = defineProps<{ status?: RunStatus | undefined }>();

const Icons: Partial<Record<RunStatus, IconAdapter>> = {
  queued: Clock,
  running: Activity,
  paused: Pause,
};
const icon = computed(() => (props.status ? Icons[props.status] : undefined) ?? SearchCheck);
</script>

<template>
  <Icon :icon="icon" :size="14" class="shrink-0" />
</template>
