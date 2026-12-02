<script setup lang="ts">
import { FocusRing } from '@wow-two-beta/fe/foundation/styles';
import { computed, useAttrs, useId } from 'vue';
import { LoaderCircle } from 'lucide-vue-next';
import { KnobSide } from './KnobSide';
import { KnobTone } from './KnobTone';
import { KnobTrackTone } from './KnobTrackTone';

/**
 * A toggle-shaped control: one pill-shaped track, 42px high, with a 34px round knob inside, 4px from its edge, that
 * slides between the start and the end in 200ms (at once under reduced motion). The words and their icon centre in the
 * space beside the knob and truncate when they do not fit. The track shows the state and the knob the action: `tone` styles the track — slightly lit
 * (`on`) while on, plain (`off`) while off, dimmed further when disabled — and `knobTone` the knob — lit `solid` when
 * it can be pressed, `off` when it cannot, dimmed with its switch. The `knob` slot is the knob's icon, drawn for every
 * tone. `isLoading` spins the knob in place of the icon and marks the control busy; `isDisabled` dims and greys the
 * whole control and stops its clicks; `readonly` draws the same look as a plain box with no action. When an
 * `aria-label` names the control, its words describe it. Under a coarse pointer the hit area grows 4px on every side.
 */
defineOptions({ name: 'KnobButton', inheritAttrs: false });
const props = withDefaults(
  defineProps<{
    knobSide: KnobSide;
    tone?: KnobTrackTone;
    knobTone?: KnobTone;
    isDisabled?: boolean;
    isLoading?: boolean;
    readonly?: boolean;
  }>(),
  { tone: KnobTrackTone.Neutral, knobTone: KnobTone.Outline, isDisabled: false, isLoading: false, readonly: false },
);
defineSlots<{ default(): unknown; knob?(): unknown }>();
const emit = defineEmits<{ click: [event: MouseEvent] }>();
const attrs = useAttrs();
const wordsId = useId();

/** Each track tone's border, fill and text. @internal */
const TrackClass = {
  [KnobTrackTone.On]: 'border-primary/45 bg-primary/16 text-primary-soft-foreground',
  [KnobTrackTone.Neutral]: 'border-border bg-transparent text-foreground',
  [KnobTrackTone.Off]: 'border-border bg-transparent text-muted-foreground',
  [KnobTrackTone.Danger]: 'border-destructive/30 bg-destructive-soft text-destructive-soft-foreground',
} as const;
/** Each track tone's hover, on a control that acts. @internal */
const TrackHoverClass = {
  [KnobTrackTone.On]: 'enabled:hover:bg-primary/22',
  [KnobTrackTone.Neutral]: 'enabled:hover:bg-muted/50',
  [KnobTrackTone.Off]: 'enabled:hover:bg-muted/50',
  [KnobTrackTone.Danger]: 'enabled:hover:bg-destructive-soft/80',
} as const;
/** Each knob tone's fill, border and icon colour. @internal */
const KnobClass = {
  [KnobTone.Soft]: 'bg-primary/30 text-primary',
  [KnobTone.Solid]: 'bg-primary text-primary-foreground',
  [KnobTone.Outline]: 'border border-border bg-card text-primary shadow-xs',
  [KnobTone.Off]: 'border border-border bg-card text-muted-foreground',
  [KnobTone.Stop]: 'border border-border bg-card text-foreground shadow-xs',
  [KnobTone.Danger]: 'bg-destructive text-destructive-foreground',
} as const;

/** The knob's inline position: 3px inside the 1px border, so 4px from the track's edge at either end. */
const knobInset = computed(() => (props.knobSide === KnobSide.Start ? '3px' : 'calc(100% - 37px)'));
/** A label names the control, so its words describe it. */
const describedBy = computed(() => {
  const own = typeof attrs['aria-describedby'] === 'string' ? attrs['aria-describedby'] : '';
  return [own, attrs['aria-label'] ? wordsId : ''].filter(Boolean).join(' ') || undefined;
});
const ownAttrs = computed(() => ({
  ...(props.readonly ? {} : { type: 'button', disabled: props.isDisabled }),
  'aria-busy': props.isLoading ? 'true' : undefined,
  'aria-describedby': describedBy.value,
  'data-knob-side': props.knobSide,
  'data-track-tone': props.tone,
}));

function press(event: MouseEvent) {
  if (props.readonly || props.isDisabled || props.isLoading) return;
  emit('click', event);
}
</script>

<template>
  <component
    :is="props.readonly ? 'div' : 'button'"
    v-bind="{ ...attrs, ...ownAttrs }"
    class="relative inline-flex h-[42px] w-full min-w-0 items-center rounded-full border text-xs font-semibold whitespace-nowrap transition-colors select-none disabled:cursor-not-allowed pointer-coarse:after:absolute pointer-coarse:after:-inset-1 pointer-coarse:after:content-['']"
    :class="[
      TrackClass[props.tone],
      props.isDisabled && 'opacity-35 grayscale',
      !props.readonly && TrackHoverClass[props.tone],
      ,
      FocusRing.Default,
    ]"
    @click="press"
  >
    <span
      class="pointer-events-none absolute top-1/2 flex size-[34px] -translate-y-1/2 items-center justify-center rounded-full transition-[inset-inline-start] duration-200 ease-out motion-reduce:transition-none"
      :class="KnobClass[props.knobTone]"
      :style="{ insetInlineStart: knobInset }"
      aria-hidden="true"
      v-bind="{ 'data-knob': '', 'data-knob-tone': props.knobTone }"
    >
      <LoaderCircle
        v-if="props.isLoading"
        :size="16"
        class="motion-safe:animate-spin"
        v-bind="{ 'data-knob-spinner': '' }"
      />
      <slot v-else name="knob"></slot>
    </span>
    <span
      :id="wordsId"
      class="flex min-w-0 flex-1 items-center justify-center gap-1.5 overflow-hidden"
      :class="props.knobSide === KnobSide.Start ? 'ps-[46px] pe-3.5' : 'ps-3.5 pe-[46px]'"
      v-bind="{ 'data-knob-words': '' }"
    >
      <slot></slot>
    </span>
  </component>
</template>
