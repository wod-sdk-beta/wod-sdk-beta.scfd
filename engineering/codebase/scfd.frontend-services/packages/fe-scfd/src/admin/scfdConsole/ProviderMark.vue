<script setup lang="ts">
import { computed } from 'vue';
import { AiBrandMark } from '@wow-two-beta/fe/domain/aiBrands';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { inertPillVariants, type InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import PillIcon from './PillIcon.vue';
import { markLabel } from './ProcessedWords';
import { Glyph } from './PostGlyphs';
import { Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * Shows the answering AI brand or the rule that tagged the post. Its tooltip shows the recorded passes and metrics.
 * Given a `variant`, it is a pill in a card's pill row: the SDK pill's tint at its `md` height, drawn square (24px), as
 * the SDK pill has no icon-only shape. Without one it is the 32px mark of the pipeline and processing rows.
 */
defineOptions({ name: 'ProviderMark' });
const props = withDefaults(
  defineProps<{
    provider?: string;
    model?: string;
    rule?: string;
    lines: readonly string[];
    variant?: InertPillVariant;
    placement?: 'top-end' | 'bottom-start';
  }>(),
  { provider: undefined, model: undefined, rule: undefined, variant: undefined, placement: 'top-end' },
);
const label = computed(() => markLabel(props.provider, props.model, props.rule));
const boxClass = computed(() =>
  props.variant
    ? inertPillVariants({ variant: props.variant, size: Size.Md, class: 'size-6 justify-center px-0' })
    : 'inline-grid size-8 place-items-center rounded-full border border-border bg-card text-foreground backdrop-blur-md',
);
</script>

<template>
  <Tooltip :open-delay="150" :placement="props.placement">
    <span
      class="shrink-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="boxClass"
      tabindex="0"
      role="img"
      :aria-label="label"
      v-bind="props.variant ? { 'data-provider-pill': '' } : {}"
    >
      <PillIcon v-if="props.rule" :name="Glyph.Branch" :size="props.variant ? 14 : 18" />
      <AiBrandMark v-else :provider="props.provider" :model="props.model" :size="props.variant ? 14 : 18" />
    </span>
    <template #content>
      <span class="grid gap-0.5 font-mono text-xs whitespace-nowrap">
        <span class="font-semibold">{{ label }}</span>
        <span v-for="line in props.lines" :key="line">{{ line }}</span>
      </span>
    </template>
  </Tooltip>
</template>
