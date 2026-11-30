<script setup lang="ts">
import { computed } from 'vue';
import { Badge, badgeVariants, BadgeVariant } from '@wow-two-beta/fe/presentation/display';
import { imagePillTintClass, panelPillTintClass } from './PostGalleryStyles';
import type { PillTone } from './SourceWords';

/**
 * One rounded pill: a state, what the last collection found, a kind or a section. A dashed border marks an absence,
 * such as `no collection yet`, and longer summaries can wrap. On a card the tint follows where the pill sits: `glass` on
 * the photo, `frost` on the blurred panel. An `icon` sits in the badge's leading slot, on the label's line and outside the
 * truncating label; a wrapping pill keeps it inline before its text instead.
 */
defineOptions({ name: 'CollectionPill' });
const props = withDefaults(
  defineProps<{ tone?: PillTone; size?: 'sm' | 'md'; shrinkable?: boolean; wrap?: boolean }>(),
  { tone: 'neutral', size: 'sm', shrinkable: false, wrap: false },
);
const slots = defineSlots<{ default(): unknown; icon?(): unknown }>();

/** Each tone's border, fill and text. @internal */
const ToneClass: Record<PillTone, string> = {
  success: 'border-success/25 bg-success-soft text-success-soft-foreground',
  warning: 'border-warning/30 bg-warning-soft text-warning-soft-foreground',
  danger: 'border-destructive/30 bg-destructive-soft text-destructive-soft-foreground',
  info: 'border-info/25 bg-info-soft text-info-soft-foreground',
  neutral: 'border-transparent bg-muted text-muted-foreground',
  dashed: 'border-dashed border-border-strong bg-transparent text-muted-foreground',
  outline: 'border-border bg-card text-foreground',
  glass: badgeVariants({ variant: BadgeVariant.Glass, isOutlined: true, class: `h-auto gap-1 ${imagePillTintClass}` }),
  glassSuccess: badgeVariants({ variant: BadgeVariant.GlassSuccess, isOutlined: true, class: 'h-auto gap-1' }),
  frost: panelPillTintClass,
};
const sizeClass = computed(() => [
  props.size === 'md' || props.tone === 'glass' || props.tone === 'glassSuccess' || props.tone === 'frost'
    ? 'min-h-7'
    : 'min-h-6',
  props.size === 'md' ? 'px-3 text-xs' : 'px-2.5 text-xs',
]);
</script>

<template>
  <Badge
    :size="props.size === 'md' ? 'md' : 'sm'"
    :is-shrinkable="props.shrinkable && !props.wrap"
    class="inline-flex h-auto max-w-full items-center gap-1 rounded-full border font-semibold"
    :class="[
      ToneClass[props.tone],
      sizeClass,
      !props.shrinkable && 'shrink-0',
      props.wrap ? 'py-0.5 whitespace-normal' : 'truncate whitespace-nowrap',
    ]"
    v-bind="{ 'data-tone': props.tone }"
  >
    <template v-if="slots.icon && !props.wrap" #leading><slot name="icon"></slot></template>
    <slot v-if="props.wrap" name="icon"></slot>
    <slot></slot>
  </Badge>
</template>
