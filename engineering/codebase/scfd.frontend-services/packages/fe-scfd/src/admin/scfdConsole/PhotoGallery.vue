<script setup lang="ts">
import { computed, ref } from 'vue';
import { PhotoPreviewGrid, PhotoPreviewLimit } from '@wod-sdk-beta/fe/presentation/display';
import { LightboxModal } from '@wod-sdk-beta/fe/presentation/overlays';
import { useContentSourceImages } from './UseContentSourceImages';

// A transparent pixel keeps the viewer from requesting a private path while its image resolves.
const PendingImage = 'data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7';

const props = withDefaults(
  defineProps<{
    images: readonly string[];
    label?: string;
    isMuted?: boolean;
    fixedHeight?: boolean;
  }>(),
  { label: 'Photos', isMuted: false, fixedHeight: false },
);

const isOpen = ref(false);
const selectedIndex = ref(0);
const selectedContentSource = computed(() =>
  isOpen.value ? props.images[Math.min(selectedIndex.value, props.images.length - 1)] : undefined,
);
const lead = useContentSourceImages(
  () => props.images.slice(0, 1),
  () => 's3',
);
const supporting = useContentSourceImages(
  () => props.images.slice(1, PhotoPreviewLimit),
  () => 's2',
);
const thumbnails = useContentSourceImages(
  () => (isOpen.value && props.images.length > 1 ? props.images : []),
  () => 's1',
);
const original = useContentSourceImages(() => (selectedContentSource.value ? [selectedContentSource.value] : []));

const previews = computed(() =>
  props.images.slice(0, PhotoPreviewLimit).map((source, index) => {
    const images = index === 0 ? lead : supporting;
    return {
      key: source,
      src: images.srcFor(source),
      unavailable: images.failed.value.has(source),
    };
  }),
);
const photos = computed(() =>
  props.images.map((source, index) => {
    const preview = previews.value[index]?.src;
    const thumbnail = thumbnails.srcFor(source) ?? preview;
    const src = original.srcFor(source) ?? preview ?? thumbnail;
    const unavailable = original.failed.value.has(source);
    return {
      src: src ?? PendingImage,
      thumbnailSrc: thumbnail ?? PendingImage,
      alt: `Photo ${index + 1}`,
      caption: unavailable
        ? src
          ? 'Full-size photo unavailable'
          : 'Photo unavailable'
        : src
          ? undefined
          : 'Loading photo…',
    };
  }),
);
</script>

<template>
  <section
    v-if="photos.length"
    :aria-label="label"
    class="@container min-w-0"
    v-bind="{ 'data-post-images': photos.length }"
  >
    <LightboxModal
      v-slot="{ openAt }"
      v-model:open="isOpen"
      v-model:index="selectedIndex"
      :images="photos"
      :label="label"
    >
      <PhotoPreviewGrid
        :images="previews"
        :total="photos.length"
        :is-height-fixed="fixedHeight"
        :is-muted="isMuted"
        @open="openAt"
      />
    </LightboxModal>
  </section>
</template>
