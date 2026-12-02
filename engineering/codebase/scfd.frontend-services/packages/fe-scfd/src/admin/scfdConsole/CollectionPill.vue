<script setup lang="ts">
import { computed } from 'vue';
import { InertPill, InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { PillTone } from './SourceWords';
import { Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * One rounded pill: a state, what the last collection found, a kind or a section. A dashed border marks an absence,
 * such as `no collection yet`, and longer summaries can wrap. The pill draws the tone it is given and never picks one;
 * `tint`, `glassSuccess` and `frost` are the SDK's over-media pills, drawn at its `md` size exactly as the SDK draws
 * them. An `icon` sits in the pill's leading slot, on the label's line and outside the truncating label; a wrapping
 * pill keeps it inline before its text instead.
 */
defineOptions({ name: 'CollectionPill' });
const props = withDefaults(
  defineProps<{ tone?: PillTone; size?: Extract<Size, 'sm' | 'md'>; shrinkable?: boolean; wrap?: boolean }>(),
  { tone: PillTone.Neutral, size: Size.Sm, shrinkable: false, wrap: false },
);
const slots = defineSlots<{ default(): unknown; icon?(): unknown }>();

/** The tones the SDK draws itself. @internal */
type SdkPillTone = typeof PillTone.Tint | typeof PillTone.GlassSuccess | typeof PillTone.Frost;

/** Each SDK tone's variant. @internal */
const SdkVariant: Record<SdkPillTone, InertPillVariant> = {
  [PillTone.Tint]: InertPillVariant.Tint,
  [PillTone.GlassSuccess]: InertPillVariant.GlassSuccess,
  [PillTone.Frost]: InertPillVariant.Frost,
};

/** Each other tone's border, fill and text. @internal */
const ToneClass: Record<Exclude<PillTone, SdkPillTone>, string> = {
  [PillTone.Success]: 'border-success/25 bg-success-soft text-success-soft-foreground',
  [PillTone.Warning]: 'border-warning/30 bg-warning-soft text-warning-soft-foreground',
  [PillTone.Danger]: 'border-destructive/30 bg-destructive-soft text-destructive-soft-foreground',
  [PillTone.Info]: 'border-info/25 bg-info-soft text-info-soft-foreground',
  [PillTone.Neutral]: 'border-transparent bg-muted text-muted-foreground',
  [PillTone.Dashed]: 'border-dashed border-border-strong bg-transparent text-muted-foreground',
  [PillTone.Outline]: 'border-border bg-card text-foreground',
};

const isSdkTone = (tone: PillTone): tone is SdkPillTone =>
  tone === PillTone.Tint || tone === PillTone.GlassSuccess || tone === PillTone.Frost;
const variant = computed(() => (isSdkTone(props.tone) ? SdkVariant[props.tone] : undefined));
const toneClass = computed(() => {
  const tone = props.tone;
  if (isSdkTone(tone)) return props.wrap ? 'h-auto' : undefined;
  return [
    'inline-flex h-auto max-w-full items-center gap-1 rounded-full border font-semibold',
    ToneClass[tone],
    props.size === Size.Md ? 'min-h-7 px-3 text-xs' : 'min-h-6 px-2.5 text-xs',
  ];
});
</script>

<template>
  <InertPill
    :variant="variant"
    :size="variant || props.size === Size.Md ? Size.Md : Size.Sm"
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
