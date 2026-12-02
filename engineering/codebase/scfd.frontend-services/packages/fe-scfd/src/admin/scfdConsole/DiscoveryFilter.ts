import { DiscoveryState } from '../../contracts';

/** Defines the state filters of a section's discoveries: every one, or a single discovery state. */
export const DiscoveryFilter = {
  /** Refers to every discovery. */
  All: 'all',
  /** Refers to the discoveries waiting for their capture. */
  Pending: DiscoveryState.Pending,
  /** Refers to the discoveries already captured. */
  Captured: DiscoveryState.Captured,
  /** Refers to the discoveries whose capture failed. */
  Failed: DiscoveryState.Failed,
  /** Refers to the discoveries whose post is gone. */
  Gone: DiscoveryState.Gone,
} as const;

export type DiscoveryFilter = (typeof DiscoveryFilter)[keyof typeof DiscoveryFilter];
