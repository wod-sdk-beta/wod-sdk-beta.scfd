import { toValue, watch, type MaybeRefOrGetter } from 'vue';
import { useReducedMotion } from '@wod-sdk-beta/fe/foundation/device';

/** One endless movement of an element. */
export interface MotionLoop {
  readonly keyframes: Keyframe[];
  /** How long one round takes (ms). */
  readonly durationMs: number;
}

/** Moves an element while `loop` gives a movement and it is in view; never where the user asked for less motion. */
export function useMotionLoop(
  element: MaybeRefOrGetter<Element | null>,
  loop: MaybeRefOrGetter<MotionLoop | undefined>,
): void {
  const isStill = useReducedMotion();
  watch(
    [() => toValue(element), () => (isStill.value ? undefined : toValue(loop))],
    ([target, movement], _, cancel) => {
      if (!target || !movement || typeof target.animate !== 'function') return;
      const animation = target.animate(movement.keyframes, { duration: movement.durationMs, iterations: Infinity });
      // Cancelling rejects this promise, and nobody else waits for it.
      animation.finished?.catch(() => {});
      // An animation nobody sees still costs a style pass on every frame.
      const observer =
        typeof IntersectionObserver === 'undefined'
          ? undefined
          : new IntersectionObserver((entries) =>
              entries.at(-1)?.isIntersecting ? animation.play() : animation.pause(),
            );
      observer?.observe(target);
      cancel(() => {
        observer?.disconnect();
        animation.cancel();
      });
    },
    { immediate: true },
  );
}
