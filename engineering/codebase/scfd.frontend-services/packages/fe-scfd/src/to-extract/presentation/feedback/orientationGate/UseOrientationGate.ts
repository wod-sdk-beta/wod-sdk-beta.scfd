import {
  computed,
  onMounted,
  onScopeDispose,
  readonly,
  ref,
  shallowRef,
  toValue,
  watch,
  type MaybeRefOrGetter,
  type Ref,
} from 'vue';
import { DeviceClass, useMediaQuery } from '@wod-sdk-beta/fe/foundation/device';
import { useEventListener } from '@wod-sdk-beta/fe/foundation/dom';
import {
  enterFullscreen,
  exitFullscreen,
  isFullscreen,
  isFullscreenSupported,
  onFullscreenChange,
  useOrientation,
} from '@wod-sdk-beta/fe/foundation/screen';
import { GateOrientation, isOrientationBlocked, screenShortSide } from './OrientationDecision';

/** The device classes a gate applies to when its caller names none. */
export const DefaultGateDevices: readonly DeviceClass[] = [DeviceClass.Phone];

/** What a gate blocks. */
export interface OrientationGateOptions {
  /** The orientation the screen does not work in. */
  readonly blocked: MaybeRefOrGetter<GateOrientation>;
  /** The device classes the gate applies to; phones when absent. */
  readonly devices?: MaybeRefOrGetter<readonly DeviceClass[] | undefined>;
  /** Whether the gate is switched off. */
  readonly isDisabled?: MaybeRefOrGetter<boolean | undefined>;
}

/** What a gate decided, and the way to turn the screen where the browser allows it. */
export interface OrientationGateState {
  /** Whether the device is held the blocked way; never on a server or before the page is mounted. */
  readonly isBlocked: Readonly<Ref<boolean>>;
  /** Whether the browser can turn the screen by itself. */
  readonly canTurn: Readonly<Ref<boolean>>;
  /** Whether the last try to turn the screen was refused. */
  readonly isRefused: Readonly<Ref<boolean>>;
  /** Enters full screen and holds the allowed orientation; call it from a press. */
  readonly turn: () => Promise<boolean>;
  /** Lets the screen rotate again and leaves the full screen the gate entered. */
  readonly release: () => void;
}

/** Decides whether a screen may show in the orientation the device is held in. */
export function useOrientationGate(options: OrientationGateOptions): OrientationGateState {
  const { orientation, supported, lock, unlock } = useOrientation();
  const isCoarsePointer = useMediaQuery('(pointer: coarse)');
  const isPortraitWindow = useMediaQuery('(orientation: portrait)');
  const shortSide = shallowRef<number>();
  const hasFullscreen = ref(false);
  const isRefused = ref(false);
  /** Whether this gate holds the orientation, and whether the full screen is its own. */
  let isHolding = false;
  let hasEntered = false;
  let isGone = false;
  let isTurning = false;

  const isOff = computed(() => toValue(options.isDisabled) === true);
  const isBlocked = computed(
    () =>
      !isOff.value &&
      isOrientationBlocked(
        {
          isCoarsePointer: isCoarsePointer.value,
          isPortraitWindow: isPortraitWindow.value,
          screenOrientation: orientation.value,
          ...(shortSide.value ? { shortSide: shortSide.value } : {}),
        },
        toValue(options.blocked),
        toValue(options.devices) ?? DefaultGateDevices,
      ),
  );

  function measure() {
    shortSide.value = screenShortSide();
  }

  onMounted(() => {
    measure();
    hasFullscreen.value = isFullscreenSupported();
  });
  // A foldable gets another screen when it opens.
  useEventListener('resize', measure);

  function release() {
    if (isHolding) unlock();
    isHolding = false;
    if (hasEntered && isFullscreen()) void exitFullscreen();
    hasEntered = false;
  }

  async function turn() {
    // A second press would take the full screen of the first for the user's own, and nobody would leave it.
    if (isTurning) return false;
    isTurning = true;
    try {
      return await enterAndHold();
    } finally {
      isTurning = false;
    }
  }

  async function enterAndHold() {
    isRefused.value = false;
    const wasFullscreen = isFullscreen();
    const entered = await enterFullscreen();
    hasEntered = !wasFullscreen && entered.ok;
    const allowed =
      toValue(options.blocked) === GateOrientation.Portrait ? GateOrientation.Landscape : GateOrientation.Portrait;
    const held = entered.ok && !isGone ? await lock(allowed) : undefined;
    isHolding = held?.ok === true;
    // The user may have left full screen, or the caller the gate, while the browser was turning.
    if (isHolding && !isGone && !isOff.value && isFullscreen()) return true;
    release();
    isRefused.value = true;
    return false;
  }

  // Leaving full screen by the browser's own gesture ends the lock too.
  const stopFollowing = onFullscreenChange(() => {
    if (!isFullscreen()) release();
  });
  watch(isOff, (isNowOff) => isNowOff && release());
  watch(isBlocked, () => (isRefused.value = false));
  onScopeDispose(() => {
    isGone = true;
    stopFollowing();
    release();
  });

  return {
    isBlocked,
    canTurn: computed(() => supported.value && hasFullscreen.value),
    isRefused: readonly(isRefused),
    turn,
    release,
  };
}
