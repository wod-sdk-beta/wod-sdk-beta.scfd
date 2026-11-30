<script setup lang="ts">
import { computed } from 'vue';
import { AiBrandMark } from '@wow-two-beta/fe/domain/aiBrands';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { badgeVariants, BadgeVariant } from '@wow-two-beta/fe/presentation/display';
import { imagePillTintClass } from './PostGalleryStyles';
import PillIcon from './PillIcon.vue';
import { markLabel } from './ProcessedWords';

/**
 * Shows the answering AI brand or the rule that tagged the post. Its tooltip shows the recorded passes and metrics.
 * `onImage` uses the glass style and `pill` matches the other cards' badges.
 */
defineOptions({ name: 'ProviderMark' });
const props = withDefaults(
  defineProps<{
    provider?: string;
    model?: string;
    rule?: string;
    lines: readonly string[];
    onImage?: boolean;
    pill?: boolean;
    placement?: 'top-end' | 'bottom-start';
  }>(),
  { provider: undefined, model: undefined, rule: undefined, onImage: false, pill: false, placement: 'top-end' },
);
const label = computed(() => markLabel(props.provider, props.model, props.rule));
const glassPill = badgeVariants({
  variant: BadgeVariant.Glass,
  isOutlined: true,
  class: `inline-grid size-7 place-items-center px-0 ${imagePillTintClass}`,
});
</script>

<template>
  <Tooltip :open-delay="150" :placement="props.placement">
    <span
      class="inline-grid shrink-0 place-items-center rounded-full border focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="[
        props.pill ? 'size-7' : 'size-8 backdrop-blur-md',
        props.onImage
          ? props.pill
            ? glassPill
            : 'border-white/20 bg-black/35 text-white'
          : 'border-border bg-card text-foreground',
      ]"
      tabindex="0"
      role="img"
      :aria-label="label"
      v-bind="props.pill ? { 'data-provider-pill': '' } : {}"
    >
      <PillIcon v-if="props.rule" name="branch" :size="props.pill ? 14 : 18" />
      <AiBrandMark v-else :provider="props.provider" :model="props.model" :size="props.pill ? 14 : 18" />
    </span>
    <template #content>
      <span class="grid gap-0.5 font-mono text-xs whitespace-nowrap">
        <span class="font-semibold">{{ label }}</span>
        <span v-for="line in props.lines" :key="line">{{ line }}</span>
      </span>
    </template>
  </Tooltip>
</template>
