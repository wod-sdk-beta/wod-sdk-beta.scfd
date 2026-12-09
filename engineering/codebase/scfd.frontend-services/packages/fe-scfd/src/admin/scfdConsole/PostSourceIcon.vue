<script setup lang="ts">
import { computed, ref } from 'vue';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import PostSourceMethodIcon from './PostSourceMethodIcon.vue';
import { imageSrcOf, readMethodOf, readMethodTitleOf } from './PostSourceWords';
import { usePostSourceImages } from './UsePostSourceImages';
import { Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * How a source is read — its website, Telegram, Instagram or a branch — as a glyph on a soft tile. `bare` drops the
 * tile for a menu row. Set `decorative` when nearby text already identifies the source type. The glyph is read-only, so
 * it is never a tab stop (a 13px target a finger cannot hit, often inside a link): a screen reader gets its `sr-only`
 * label and a mouse gets the tooltip.
 */
defineOptions({ name: 'PostSourceIcon' });
const props = withDefaults(
  defineProps<{
    type: string;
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
const method = computed(() => readMethodOf(props.type));
const title = computed(() => readMethodTitleOf(props.type, props.readMethod));
const failed = ref<string>();
const images = usePostSourceImages(() => {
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
      <PostSourceMethodIcon v-else :method="method" :size="Sizes[props.size].glyph" />
      <span v-if="!props.decorative" class="sr-only">{{ title }}</span>
    </span>
  </Tooltip>
</template>
