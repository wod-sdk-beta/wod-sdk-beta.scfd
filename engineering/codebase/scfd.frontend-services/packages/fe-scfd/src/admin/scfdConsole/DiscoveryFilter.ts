import { DiscoveryStatus } from '../../contracts';

/** Defines the state filters of a section's discoveries: every one, or a single discovery state. */
export const DiscoveryFilter = {
  /** Refers to every discovery. */
  All: 'all',
  /** Refers to the discoveries waiting for their capture. */
  Pending: DiscoveryStatus.Pending,
  /** Refers to the discoveries already captured. */
  Captured: DiscoveryStatus.Captured,
  /** Refers to the discoveries whose capture failed. */
  Failed: DiscoveryStatus.Failed,
  /** Refers to the discoveries whose post is gone. */
  Gone: DiscoveryStatus.Gone,
} as const;

export type DiscoveryFilter = (typeof DiscoveryFilter)[keyof typeof DiscoveryFilter];
