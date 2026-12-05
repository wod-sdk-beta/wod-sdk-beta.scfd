<script setup lang="ts">
import { PostPanel } from '@wow-two-beta/fe-scfd/admin';

/** Composes the shared post page for one post of one source, at `/sources/{id}/posts/{postId}`. */
defineOptions({ name: 'PostPage' });
const props = defineProps<{ postSourceId: string; postId: string }>();
</script>

<template>
  <PostPanel :post-source-id="props.postSourceId" :post-id="props.postId" />
</template>
