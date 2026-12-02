<script setup lang="ts">
import { computed } from 'vue';
import { InertPill, InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import type { PillTone } from './SourceWords';

/**
 * One rounded pill: a state, what the last collection found, a kind or a section. A dashed border marks an absence,
 * such as `no collection yet`, and longer summaries can wrap. The pill draws the tone it is given and never picks one;
 * `glass`, `glassSuccess` and `frost` are the SDK's over-media pills, drawn at its `md` size exactly as the SDK draws
 * them. An `icon` sits in the pill's leading slot, on the label's line and outside the truncating label; a wrapping
 * pill keeps it inline before its text instead.
 */
defineOptions({ name: 'CollectionPill' });
const props = withDefaults(
  defineProps<{ tone?: PillTone; size?: 'sm' | 'md'; shrinkable?: boolean; wrap?: boolean }>(),
  { tone: 'neutral', size: 'sm', shrinkable: false, wrap: false },
);
const slots = defineSlots<{ default(): unknown; icon?(): unknown }>();

/** The tones the SDK draws itself. @internal */
type SdkPillTone = 'glass' | 'glassSuccess' | 'frost';

/** Each SDK tone's variant. @internal */
const SdkVariant: Record<SdkPillTone, InertPillVariant> = {
  glass: InertPillVariant.Glass,
  glassSuccess: InertPillVariant.GlassSuccess,
  frost: InertPillVariant.Frost,
};

/** Each other tone's border, fill and text. @internal */
const ToneClass: Record<Exclude<PillTone, SdkPillTone>, string> = {
  success: 'border-success/25 bg-success-soft text-success-soft-foreground',
  warning: 'border-warning/30 bg-warning-soft text-warning-soft-foreground',
  danger: 'border-destructive/30 bg-destructive-soft text-destructive-soft-foreground',
  info: 'border-info/25 bg-info-soft text-info-soft-foreground',
  neutral: 'border-transparent bg-muted text-muted-foreground',
  dashed: 'border-dashed border-border-strong bg-transparent text-muted-foreground',
  outline: 'border-border bg-card text-foreground',
};

const isSdkTone = (tone: PillTone): tone is SdkPillTone =>
  tone === 'glass' || tone === 'glassSuccess' || tone === 'frost';
const variant = computed(() => (isSdkTone(props.tone) ? SdkVariant[props.tone] : undefined));
const toneClass = computed(() => {
  const tone = props.tone;
  if (isSdkTone(tone)) return props.wrap ? 'h-auto' : undefined;
  return [
    'inline-flex h-auto max-w-full items-center gap-1 rounded-full border font-semibold',
    ToneClass[tone],
    props.size === 'md' ? 'min-h-7 px-3 text-xs' : 'min-h-6 px-2.5 text-xs',
  ];
});
</script>

<template>
  <InertPill
    :variant="variant"
    :size="variant || props.size === 'md' ? 'md' : 'sm'"
    :is-shrinkable="props.shrinkable && !props.wrap"
    :class="[
      toneClass,
      !props.shrinkable && 'shrink-0',
      props.wrap ? 'py-0.5 whitespace-normal' : 'truncate whitespace-nowrap',
    ]"
    v-bind="{ 'data-tone': props.tone }"
  >
    <template v-if="slots.icon && !props.wrap" #leading><slot name="icon"></slot></template>
    <slot v-if="props.wrap" name="icon"></slot>
    <slot></slot>
  </InertPill>
</template>
