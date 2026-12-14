<script setup lang="ts">
import { computed } from 'vue';
import { Activity, Clock, FolderDown } from 'lucide-vue-next';
import { Icon, type IconAdapter } from '@wod-sdk-beta/fe/foundation/icons';
import type { ContentSourcePostFollowUpCaptureStatus } from '../../contracts';

/** Identifies a run in flight, or a past run, which always shows the collection icon. */
defineOptions({ name: 'LastPostFollowUpCaptureIcon' });
const props = defineProps<{ status?: ContentSourcePostFollowUpCaptureStatus | undefined }>();

const Icons: Partial<Record<ContentSourcePostFollowUpCaptureStatus, IconAdapter>> = {
  queued: Clock,
  running: Activity,
};
const icon = computed(() => (props.status ? Icons[props.status] : undefined) ?? FolderDown);
</script>

<template>
  <Icon :icon="icon" :size="14" class="shrink-0" />
</template>
