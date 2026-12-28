<script setup lang="ts">
import { computed, ref } from 'vue';
import { imageSrcOf } from './WebAddresses';
import { readMethodOf, ReadMethod } from './ContentSourceWords';
import { useContentSourceImages } from './UseContentSourceImages';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';

/** A source as a brand tile showing who publishes it: a favicon or the name's initial; the default slot overlays it. */
defineOptions({ name: 'ContentSourceAvatar' });
const props = withDefaults(
  defineProps<{
    platformInstanceType: string;
    faviconUrl?: string;
    brandFaviconUrl?: string;
    name: string;
    size: Extract<Size, 'md' | 'lg'>;
  }>(),
  {
    faviconUrl: undefined,
    brandFaviconUrl: undefined,
  },
);
const method = computed(() => readMethodOf(props.platformInstanceType));
const candidates = computed(() =>
  (method.value === ReadMethod.Site ? [props.faviconUrl, props.brandFaviconUrl] : [props.brandFaviconUrl])
    .map(imageSrcOf)
    .filter((url): url is string => !!url),
);
const failed = ref<ReadonlySet<string>>(new Set());
const images = useContentSourceImages(() => candidates.value);
const favicon = computed(() =>
  candidates.value.map(images.srcFor).find((src): src is string => !!src && !failed.value.has(src)),
);
const initial = computed(() => (props.name.match(/[\p{L}\p{N}]/u)?.[0] ?? props.name.trim().charAt(0)).toUpperCase());

function dropFavicon(src: string) {
  failed.value = new Set([...failed.value, src]);
}

/** Each size's tile. @internal */
const Sizes = {
  md: { tile: 'size-10 text-base' },
  lg: { tile: 'size-14 text-xl' },
} as const;
</script>

<template>
  <span class="inline-flex shrink-0">
    <span
      class="relative inline-flex items-center justify-center overflow-hidden rounded-xl bg-card bg-linear-to-b from-primary-soft to-primary-soft font-semibold text-primary"
      :class="Sizes[props.size].tile"
      aria-hidden="true"
      v-bind="{ 'data-source-avatar': '' }"
    >
      <img
        v-if="favicon"
        :key="favicon"
        :src="favicon"
        alt=""
        class="size-[60%] object-contain"
        @error="dropFavicon(favicon)"
      />
      <span v-else>{{ initial }}</span>
      <slot></slot>
    </span>
  </span>
</template>
