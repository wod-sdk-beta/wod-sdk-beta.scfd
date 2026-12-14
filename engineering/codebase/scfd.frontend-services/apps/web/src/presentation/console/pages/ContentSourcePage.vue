<script setup lang="ts">
import { ContentSourcePanel, type ContentSourceTab } from '@wod-sdk-beta/fe-scfd/admin';
import { useGalleryView } from '../../../application/preferences/UseGalleryView';

/** Composes the shared source page on one of its tabs; the Posts tab takes the remembered view, Runs its day. */
defineOptions({ name: 'ContentSourcePage' });
const props = defineProps<{ contentSourceId: string; tab: ContentSourceTab; day?: string }>();
const view = useGalleryView();
</script>

<template>
  <ContentSourcePanel :content-source-id="props.contentSourceId" :tab="props.tab" :view="view" :day="props.day" />
</template>
