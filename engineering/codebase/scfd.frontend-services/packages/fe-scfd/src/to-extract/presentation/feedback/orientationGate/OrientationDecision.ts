import { DeviceClass } from '@wod-sdk-beta/fe/foundation/device';
import type { ScreenOrientationType } from '@wod-sdk-beta/fe/foundation/screen';

/** Defines the two ways a screen can be held. */
export const GateOrientation = {
  /** Refers to a screen higher than wide. */
  Portrait: 'portrait',
  /** Refers to a screen wider than high. */
  Landscape: 'landscape',
} as const;

export type GateOrientation = (typeof GateOrientation)[keyof typeof GateOrientation];

/** The shorter side from which a touch screen is a tablet or an opened foldable (CSS pixels). */
export const TabletShortSide = 600;

/** What the browser says about the device, as far as it knows. */
export interface OrientationMeasure {
  /** The shorter side of the whole screen, not of the window; nothing where the browser does not say. */
  readonly shortSide?: number;
  /** Whether the primary pointer is a finger. */
  readonly isCoarsePointer: boolean;
  /** What `screen.orientation` says; nothing where the browser has none. */
  readonly screenOrientation: ScreenOrientationType | null;
  /** Whether the window is higher than wide, by its media query. */
  readonly isPortraitWindow: boolean;
}

/** The device by its pointer and its whole screen, so neither a narrow window nor an open keyboard changes it. */
export function gateDeviceOf({
  shortSide,
  isCoarsePointer,
}: Pick<OrientationMeasure, 'shortSide' | 'isCoarsePointer'>): DeviceClass {
  if (!isCoarsePointer || !shortSide) return DeviceClass.Desktop;
  return shortSide < TabletShortSide ? DeviceClass.Phone : DeviceClass.Tablet;
}

/** The shorter side of the whole screen, or nothing where the browser does not say. */
export function screenShortSide(): number | undefined {
  const { width, height } = globalThis.screen ?? {};
  return Math.min(width!, height!) || undefined;
}

/** The device this page runs on, read once and at once; a desktop where the browser does not say. */
export function readGateDevice(): DeviceClass {
  const shortSide = screenShortSide();
  const isCoarsePointer = globalThis.matchMedia?.('(pointer: coarse)').matches ?? false;
  return gateDeviceOf({ isCoarsePointer, ...(shortSide ? { shortSide } : {}) });
}

/** How the device is held: by its own word, and by the window's shape only where it has none. */
export function gateOrientationOf(measure: OrientationMeasure): GateOrientation {
  const isPortrait = measure.screenOrientation?.startsWith(GateOrientation.Portrait) ?? measure.isPortraitWindow;
  return isPortrait ? GateOrientation.Portrait : GateOrientation.Landscape;
}

/** Whether a screen that does not work in `blocked` is held that way on one of the `devices`. */
export function isOrientationBlocked(
  measure: OrientationMeasure,
  blocked: GateOrientation,
  devices: readonly DeviceClass[],
): boolean {
  return devices.includes(gateDeviceOf(measure)) && gateOrientationOf(measure) === blocked;
}
