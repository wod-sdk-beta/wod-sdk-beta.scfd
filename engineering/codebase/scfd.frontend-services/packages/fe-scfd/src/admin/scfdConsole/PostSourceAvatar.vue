<script setup lang="ts">
import { computed, ref } from 'vue';
import { imageSrcOf, readMethodOf, ReadMethod } from './PostSourceWords';
import { usePostSourceImages } from './UsePostSourceImages';
import { Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * A source as a brand tile showing who publishes it: a favicon, the publisher's brand favicon or the name's initial. A
 * website shows its own favicon, then its publisher's; Telegram, Instagram and the rest show the publisher's brand favicon, as
 * their own picture is the channel's. With no favicon to show — no copy stored, or one that failed to load — the tile
 * shows the initial. The tile is aria-hidden: the source's type is named elsewhere. The default slot draws an overlay
 * over the tile, clipped to its rounded corners.
 */
defineOptions({ name: 'PostSourceAvatar' });
const props = withDefaults(
  defineProps<{
    family: string;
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
const method = computed(() => readMethodOf(props.family));
const candidates = computed(() =>
  (method.value === ReadMethod.Site ? [props.faviconUrl, props.brandFaviconUrl] : [props.brandFaviconUrl])
    .map(imageSrcOf)
    .filter((url): url is string => !!url),
);
const failed = ref<ReadonlySet<string>>(new Set());
const images = usePostSourceImages(() => candidates.value);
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
