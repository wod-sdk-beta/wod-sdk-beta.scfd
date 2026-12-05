<script setup lang="ts">
import { PostSourcePanel, type PostSourceTab } from '@wow-two-beta/fe-scfd/admin';
import { useGalleryView } from '../../../application/preferences/UseGalleryView';

/** Composes the shared source page on one of its tabs; the Posts tab takes the remembered view, Runs its day. */
defineOptions({ name: 'PostSourcePage' });
const props = defineProps<{ postSourceId: string; tab: PostSourceTab; day?: string }>();
const view = useGalleryView();
</script>

<template>
  <PostSourcePanel :post-source-id="props.postSourceId" :tab="props.tab" :view="view" :day="props.day" />
</template>
