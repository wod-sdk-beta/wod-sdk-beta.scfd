<script setup lang="ts">
import { computed, type Component } from 'vue';
import { FolderSync } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { CoarseHitArea, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { InertPill, type InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { ageOf, agoOf } from './DateWords';
import { PostDateKind } from './PostDateKind';
import { Glyph, Glyphs } from './PostGlyphs';
import { consoleTexts } from './ConsoleLanguage';

const DateIcons: Record<PostDateKind, Component> = {
  [PostDateKind.Posted]: Glyphs[Glyph.Posted],
  [PostDateKind.Collected]: Glyphs[Glyph.Collected],
  [PostDateKind.Updated]: FolderSync,
  [PostDateKind.Removed]: Glyphs[Glyph.Deleted],
};

/** One of a post's dates as the SDK pill at `md`, its exact age in the tooltip; the caller picks the variant. */
defineOptions({ name: 'PostAgePill' });
const props = defineProps<{ at: string; kind: PostDateKind; variant: InertPillVariant }>();
const age = computed(() => ageOf(props.at, undefined, true));
const hint = computed(() => consoleTexts().posts.dates[props.kind](agoOf(props.at)));
</script>

<template>
  <Tooltip v-if="age && age !== '—'" :content="hint" :open-delay="200">
    <InertPill
      :variant="props.variant"
      :size="Size.Md"
      is-focusable
      class="relative z-10 shrink-0 tabular-nums"
      :class="CoarseHitArea.After"
      v-bind="{ 'aria-label': hint, 'data-post-age': props.kind }"
    >
      <template #leading><Icon :icon="DateIcons[props.kind]" /></template>
      <time :datetime="props.at">{{ age }}</time>
    </InertPill>
  </Tooltip>
</template>
