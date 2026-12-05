<script setup lang="ts">
import { ProcessedPostPanel } from '@wow-two-beta/fe-scfd/admin';

/** Composes the shared processed-post page for one post of one source, at `/sources/{id}/processed/{postId}`. */
defineOptions({ name: 'ProcessedPostPage' });
const props = defineProps<{ postSourceId: string; postId: string }>();
</script>

<template>
  <ProcessedPostPanel :post-source-id="props.postSourceId" :post-id="props.postId" />
</template>
