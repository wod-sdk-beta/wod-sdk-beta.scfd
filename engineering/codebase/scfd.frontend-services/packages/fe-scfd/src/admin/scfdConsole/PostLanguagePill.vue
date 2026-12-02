<script setup lang="ts">
import { computed } from 'vue';
import { CoarseHitArea, Size } from '@wow-two-beta/fe/foundation/styles';
import { InertPill, type InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import PillIcon from './PillIcon.vue';
import { languageName } from './SourceSections';
import { Glyph } from './PostGlyphs';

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
      class="relative z-10 shrink-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ tabindex: 0, 'aria-label': name, 'data-post-language': '' }"
    >
      <template #leading><PillIcon :name="Glyph.Language" /></template>
      {{ (props.compact ? props.language : name).toLowerCase() }}
    </InertPill>
  </Tooltip>
</template>
