<script setup lang="ts">
import { PostPanel } from '@wod-sdk-beta/fe-scfd/admin';

/** Composes the shared post page for one post of one source, at `/sources/{id}/posts/{postId}`. */
defineOptions({ name: 'PostPage' });
const props = defineProps<{ contentSourceId: string; postId: string }>();
</script>

<template>
  <PostPanel :content-source-id="props.contentSourceId" :post-id="props.postId" />
</template>
