<script setup lang="ts">
import { computed, useTemplateRef } from 'vue';
import { useMotionLoop } from '../../../foundation/motion/UseMotionLoop';
import { GateOrientation } from './OrientationDecision';

/** A drawing of a phone that turns the way the screen needs; it holds still under reduced motion. */
defineOptions({ name: 'TurningPhone' });

const props = defineProps<{ blocked: GateOrientation }>();

/** How long one turn with its rests takes (ms). @internal */
const TurnMs = 3200;

const phone = useTemplateRef<SVGGElement>('phone');
const from = computed(() => (props.blocked === GateOrientation.Portrait ? 0 : -90));
const to = computed(() => (props.blocked === GateOrientation.Portrait ? -90 : 0));

useMotionLoop(phone, () => {
  const start = { transform: `rotate(${from.value}deg)` };
  const end = { transform: `rotate(${to.value}deg)` };
  return {
    keyframes: [
      { ...start, offset: 0 },
      { ...start, offset: 0.2, easing: 'cubic-bezier(0.65, 0, 0.35, 1)' },
      { ...end, offset: 0.5 },
      { ...end, offset: 0.9, easing: 'ease-in' },
      { ...start, offset: 1 },
    ],
    durationMs: TurnMs,
  };
});
</script>

<template>
  <svg viewBox="0 0 160 160" width="160" height="160" fill="none" aria-hidden="true">
    <circle cx="80" cy="80" r="76" class="fill-primary/8" />
    <!-- Where the phone stands now, and the arrow to where it goes. -->
    <rect
      x="54"
      y="34"
      width="52"
      height="92"
      rx="10"
      stroke-width="2"
      stroke-dasharray="5 5"
      class="stroke-border-strong"
      :transform="`rotate(${from} 80 80)`"
    />
    <g ref="phone" style="transform-origin: 80px 80px" :style="{ transform: `rotate(${to}deg)` }">
      <rect x="54" y="34" width="52" height="92" rx="10" stroke-width="3" class="fill-card stroke-primary" />
      <rect x="72" y="40" width="16" height="3" rx="1.5" class="fill-primary/60" />
      <circle cx="80" cy="118" r="2.5" class="fill-primary/60" />
      <!-- A flow that has room only on the wide side. -->
      <path d="M80 58 V102" stroke-width="2" stroke-dasharray="4 3" class="stroke-primary/60" />
      <rect x="73" y="51" width="14" height="14" rx="4" class="fill-card stroke-primary" stroke-width="1.5" />
      <rect x="73" y="73" width="14" height="14" rx="4" class="fill-card stroke-primary" stroke-width="1.5" />
      <rect x="73" y="95" width="14" height="14" rx="4" class="fill-card stroke-primary" stroke-width="1.5" />
    </g>
    <!-- Drawn for a turn to the left, mirrored for one to the right. -->
    <g
      stroke-width="3"
      stroke-linecap="round"
      stroke-linejoin="round"
      class="stroke-primary"
      :transform="blocked === GateOrientation.Portrait ? undefined : 'translate(160 0) scale(-1 1)'"
    >
      <path d="M118 34 A58 58 0 0 1 137 68" />
      <path d="M112 41 L116 32 L126 34" />
    </g>
  </svg>
</template>
