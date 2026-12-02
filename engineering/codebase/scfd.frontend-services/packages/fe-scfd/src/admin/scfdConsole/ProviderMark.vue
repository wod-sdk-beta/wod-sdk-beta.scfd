<script setup lang="ts">
import { computed } from 'vue';
import { AiBrandMark } from '@wow-two-beta/fe/domain/aiBrands';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { InertPill, InertPillShape, InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import PillIcon from './PillIcon.vue';
import { markAttrsOf, markLabel } from './ProcessedWords';
import { Glyph } from './PostGlyphs';
import { Size, SurfaceBlur } from '@wow-two-beta/fe/foundation/styles';

/**
 * Shows the answering AI brand or the rule that tagged the post. Its tooltip shows the recorded passes and metrics.
 * Given a `variant`, it is a pill in a card's pill row: the SDK pill's tint at its `md` height, as a circle. Without
 * one it is the `xl` circle of the pipeline and processing rows: a card fill and an edge.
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
</script>

<template>
  <Tooltip :open-delay="150" :placement="props.placement">
    <InertPill
      :variant="props.variant ?? InertPillVariant.Surface"
      :size="props.variant ? Size.Md : Size.Xl"
      :shape="InertPillShape.Circle"
      :blur="SurfaceBlur.Md"
      :is-outlined="!props.variant"
      is-focusable
      v-bind="props.variant ? { ...markAttrsOf(label), 'data-provider-pill': '' } : markAttrsOf(label)"
    >
      <PillIcon v-if="props.rule" :name="Glyph.Branch" :size="props.variant ? 14 : 18" />
      <AiBrandMark v-else :provider="props.provider" :model="props.model" :size="props.variant ? 14 : 18" />
    </InertPill>
    <template #content>
      <span class="grid gap-0.5 font-mono text-xs whitespace-nowrap">
        <span class="font-semibold">{{ label }}</span>
        <span v-for="line in props.lines" :key="line">{{ line }}</span>
      </span>
    </template>
  </Tooltip>
</template>
