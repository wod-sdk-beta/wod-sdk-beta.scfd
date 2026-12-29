<script setup lang="ts">
import { computed } from 'vue';
import { AiBrandMark } from '@wod-sdk-beta/fe/domain/aiBrands';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { InertPill, InertPillShape, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import PillIcon from './PillIcon.vue';
import { markAttrsOf, markLabel } from './ModelAnswerWords';
import { Glyph } from './PostGlyphs';
import { CoarseHitArea, Size, SurfaceBlur } from '@wod-sdk-beta/fe/foundation/styles';

/** The answering AI brand or the rule that tagged the post; with a `variant` it is a pill, else the `xl` circle. */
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
      class="relative"
      :class="CoarseHitArea.After"
      v-bind="props.variant ? { ...markAttrsOf(label), 'data-provider-pill': '' } : markAttrsOf(label)"
    >
      <PillIcon v-if="props.rule" :name="Glyph.Branch" :size="props.variant ? 14 : 18" />
      <AiBrandMark v-else :provider="props.provider" :model="props.model" :size="props.variant ? 14 : 18" />
    </InertPill>
    <template #content>
      <!-- A line wraps on a phone, where the longer words of a language would run past the screen. -->
      <span class="grid gap-0.5 font-mono text-xs max-sm:max-w-[calc(100vw-3rem)] sm:whitespace-nowrap">
        <span class="font-semibold">{{ label }}</span>
        <span v-for="line in props.lines" :key="line">{{ line }}</span>
      </span>
    </template>
  </Tooltip>
</template>
