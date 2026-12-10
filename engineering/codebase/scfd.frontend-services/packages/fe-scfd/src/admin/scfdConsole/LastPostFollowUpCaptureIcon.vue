<script setup lang="ts">
import { computed } from 'vue';
import { Activity, Clock, FolderDown } from 'lucide-vue-next';
import { Icon, type IconAdapter } from '@wow-two-beta/fe/foundation/icons';
import type { PostSourcePostFollowUpCaptureStatus } from '../../contracts';

/** Identifies a run in flight, or a past run, which always shows the collection icon. */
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
