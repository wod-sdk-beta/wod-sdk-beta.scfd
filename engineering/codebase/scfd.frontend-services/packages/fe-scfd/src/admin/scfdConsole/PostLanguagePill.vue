<script setup lang="ts">
import { computed } from 'vue';
import { CoarseHitArea, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { InertPill, type InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import PillIcon from './PillIcon.vue';
import { languageName } from './ContentSourceSections';
import { Glyph } from './PostGlyphs';
import { consoleLocale } from './ConsoleLanguage';

/** A post's language as the SDK pill at `md`, its full name in the tooltip; the caller picks the variant. */
defineOptions({ name: 'PostLanguagePill' });
const props = defineProps<{ language: string; variant: InertPillVariant; compact?: boolean }>();
const name = computed(() => languageName(props.language));
</script>

<template>
  <Tooltip :content="name" :open-delay="200">
    <InertPill
      :variant="props.variant"
      :size="Size.Md"
      is-focusable
      class="relative z-10 shrink-0"
      :class="CoarseHitArea.After"
      v-bind="{ 'aria-label': name, 'data-post-language': '' }"
    >
      <template #leading><PillIcon :name="Glyph.Language" /></template>
      {{ (props.compact ? props.language : name).toLocaleLowerCase(consoleLocale()) }}
    </InertPill>
  </Tooltip>
</template>
