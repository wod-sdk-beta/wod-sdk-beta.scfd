<script setup lang="ts">
import { computed } from 'vue';
import { Activity, Clock, FolderDown } from 'lucide-vue-next';
import { Icon, type IconAdapter } from '@wow-two-beta/fe/foundation/icons';
import type { PostSourcePostFollowUpCaptureStatus } from '../../contracts';

/**
 * Identifies a run in flight, or a past run. A past run always shows the collection icon: its outcome lives in the tone
 * and the tooltip, since an outcome icon beside the age reads as part of it (`⊖ 1 day`).
 */
defineOptions({ name: 'LastPostFollowUpCaptureIcon' });
const props = defineProps<{ status?: PostSourcePostFollowUpCaptureStatus | undefined }>();

const Icons: Partial<Record<PostSourcePostFollowUpCaptureStatus, IconAdapter>> = {
  queued: Clock,
  running: Activity,
};
const icon = computed(() => (props.status ? Icons[props.status] : undefined) ?? FolderDown);
</script>

<template>
  <Icon :icon="icon" :size="14" class="shrink-0" />
</template>
