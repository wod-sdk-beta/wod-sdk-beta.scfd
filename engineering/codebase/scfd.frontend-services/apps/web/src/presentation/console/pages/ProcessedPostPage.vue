<script setup lang="ts">
import { ProcessedPostPanel } from '@wod-sdk-beta/fe-scfd/admin';

/** Composes the shared processed-post page for one post of one source, at `/sources/{id}/processed/{postId}`. */
defineOptions({ name: 'ProcessedPostPage' });
const props = defineProps<{ contentSourceId: string; postId: string }>();
</script>

<template>
  <ProcessedPostPanel :content-source-id="props.contentSourceId" :post-id="props.postId" />
</template>
