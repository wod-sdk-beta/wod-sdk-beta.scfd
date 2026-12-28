<script setup lang="ts">
import { watch, type ImgHTMLAttributes } from 'vue';
import type { ContentSourceImagePreset } from '../../contracts/ContentSourceImagePolicyModel';
import { useContentSourceImages } from './UseContentSourceImages';

const props = defineProps<{
  src: string;
  alt?: string;
  preset?: ContentSourceImagePreset;
  loading?: 'lazy' | 'eager';
  decoding?: 'async' | 'sync' | 'auto';
  referrerpolicy?: ImgHTMLAttributes['referrerpolicy'];
}>();
const emit = defineEmits<{ load: []; error: [] }>();
const images = useContentSourceImages(
  () => [props.src],
  () => props.preset,
);
watch(
  () => images.failed.value.has(props.src),
  (failed) => {
    if (failed) emit('error');
  },
);
</script>

<template>
  <img
    v-if="images.urls.value[0]"
    :src="images.urls.value[0]"
    :alt="props.alt ?? ''"
    :loading="props.loading"
    :decoding="props.decoding"
    :referrerpolicy="props.referrerpolicy"
    @load="emit('load')"
    @error="emit('error')"
  />
</template>
