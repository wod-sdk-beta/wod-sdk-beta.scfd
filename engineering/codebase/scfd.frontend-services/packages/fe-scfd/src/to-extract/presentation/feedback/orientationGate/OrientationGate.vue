<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, useId, useTemplateRef, watch } from 'vue';
import type { DeviceClass } from '@wod-sdk-beta/fe/foundation/device';
import { Button } from '@wod-sdk-beta/fe/presentation/actions';
import type { GateOrientation } from './OrientationDecision';
import { DefaultOrientationGateLabels, type OrientationGateLabels } from './OrientationGateLabels';
import TurningPhone from './TurningPhone.vue';
import { DefaultGateDevices, useOrientationGate } from './UseOrientationGate';

/** Holds a screen back while the device is held a way the screen does not work, and says how to go on. */
defineOptions({ name: 'OrientationGate' });

const props = withDefaults(
  defineProps<{
    /** The orientation the screen does not work in. */
    blocked: GateOrientation;
    /** The device classes the gate applies to; phones when absent. */
    devices?: readonly DeviceClass[];
    isDisabled?: boolean;
    labels?: Partial<OrientationGateLabels>;
  }>(),
  { devices: () => DefaultGateDevices, isDisabled: false, labels: undefined },
);
defineSlots<{
  /** The screen; it stays mounted, hidden and inert, while the gate is up. */
  default?(): unknown;
  /** Another way on, such as a link to a view that works in this orientation. */
  alternative?(): unknown;
}>();

const titleId = useId();
const screen = useTemplateRef<HTMLElement>('screen');
const gate = useTemplateRef<HTMLElement>('gate');
const texts = computed(() => ({ ...DefaultOrientationGateLabels, ...props.labels }));
const { isBlocked, canTurn, isRefused, turn } = useOrientationGate({
  blocked: () => props.blocked,
  devices: () => props.devices,
  isDisabled: () => props.isDisabled,
});

/** The control that had the focus when the gate came up over it. */
let covered: HTMLElement | undefined;

// Before the page is drawn again: a hidden control has lost the focus by then.
watch(isBlocked, (isUp) => {
  const active = document.activeElement;
  if (isUp) {
    covered = active instanceof HTMLElement && screen.value?.contains(active) ? active : undefined;
    if (covered) void nextTick(() => gate.value?.focus());
    // What stands above can push the gate under the page's bottom bar; a router first puts a new page at its top.
    requestAnimationFrame(() => gate.value?.scrollIntoView({ block: 'nearest' }));
    return;
  }
  const target = covered;
  covered = undefined;
  // Only a focus the gate still holds goes back; one the user moved elsewhere stays there.
  if (!target || !(gate.value?.contains(active) || active === document.body)) return;
  void nextTick(() => target.isConnected && target.focus());
});
onBeforeUnmount(() => (covered = undefined));
</script>

<template>
  <div class="min-w-0">
    <div
      ref="screen"
      :class="isBlocked ? 'hidden' : 'contents'"
      :inert="isBlocked"
      v-bind="{ 'data-gated-screen': '' }"
    >
      <slot></slot>
    </div>
    <section
      v-if="isBlocked"
      ref="gate"
      tabindex="-1"
      class="mx-auto grid max-w-sm -scroll-my-8 justify-items-center gap-5 px-4 py-10 text-center outline-hidden"
      :aria-labelledby="titleId"
      v-bind="{ 'data-orientation-gate': blocked }"
    >
      <!-- On a low screen the drawing gives way to the words: 22rem hold them, the controls and a page's two bars. -->
      <TurningPhone :blocked="blocked" class="h-[clamp(5rem,100svh-22rem,10rem)] w-auto" />
      <div class="grid gap-1.5">
        <h2 :id="titleId" class="text-xl font-semibold tracking-tight">{{ texts.title }}</h2>
        <p class="text-sm text-balance text-muted-foreground">{{ texts.description }}</p>
      </div>
      <div class="grid w-full justify-items-center gap-3">
        <Button v-if="canTurn" @click="turn">{{ texts.turn }}</Button>
        <slot name="alternative"></slot>
      </div>
      <p v-if="isRefused" role="alert" class="text-sm text-balance text-muted-foreground">{{ texts.refused }}</p>
    </section>
  </div>
</template>
