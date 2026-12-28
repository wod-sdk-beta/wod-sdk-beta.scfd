<script setup lang="ts">
import { computed, ref } from 'vue';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import ContentSourceMethodIcon from './ContentSourceMethodIcon.vue';
import { imageSrcOf } from './WebAddresses';
import { readMethodOf, readMethodTitleOf } from './ContentSourceWords';
import { useContentSourceImages } from './UseContentSourceImages';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';

/** How a source is read — its website, Telegram, Instagram or a branch — as a glyph on a soft tile; `bare` drops it. */
defineOptions({ name: 'ContentSourceIcon' });
const props = withDefaults(
  defineProps<{
    platformInstanceType: string;
    /** The way the source is read; a website's title says it. */
    readMethod?: string;
    faviconUrl?: string;
    size?: Extract<Size, 'xs' | 'sm' | 'md' | 'lg'>;
    bare?: boolean;
    decorative?: boolean;
  }>(),
  {
    readMethod: undefined,
    faviconUrl: undefined,
    size: Size.Md,
    bare: false,
    decorative: false,
  },
);
const method = computed(() => readMethodOf(props.platformInstanceType));
const title = computed(() => readMethodTitleOf(props.platformInstanceType, props.readMethod));
const failed = ref<string>();
const images = useContentSourceImages(() => {
  const url = imageSrcOf(props.faviconUrl);
  return url ? [url] : [];
});
const favicon = computed(() => {
  const url = images.urls.value[0];
  return url && url !== failed.value ? url : undefined;
});
/** Each size's tile and glyph. @internal */
const Sizes = {
  xs: { tile: 'size-5 rounded', glyph: 13 },
  sm: { tile: 'size-7 rounded-md', glyph: 15 },
  md: { tile: 'size-9 rounded-lg', glyph: 18 },
  lg: { tile: 'size-14 rounded-xl', glyph: 26 },
} as const;
</script>

<template>
  <Tooltip :content="title" :is-disabled="props.decorative" :open-delay="200">
    <span
      class="inline-flex shrink-0 items-center justify-center text-primary"
      :class="props.bare ? '' : ['bg-primary-soft', Sizes[props.size].tile]"
      :aria-hidden="props.decorative || undefined"
      v-bind="{ 'data-read-method': method }"
    >
      <img
        v-if="favicon"
        :key="favicon"
        :src="favicon"
        :width="Sizes[props.size].glyph"
        :height="Sizes[props.size].glyph"
        alt=""
        class="object-contain"
        @error="failed = favicon"
      />
      <ContentSourceMethodIcon v-else :method="method" :size="Sizes[props.size].glyph" />
      <span v-if="!props.decorative" class="sr-only">{{ title }}</span>
    </span>
  </Tooltip>
</template>
