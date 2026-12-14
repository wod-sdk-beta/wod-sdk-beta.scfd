import type { PlatformInstanceType } from './RegistrationEnums';

/** Defines an instance's state with a source: `new` never turned on, `on` collecting, `off` turned off. */
export const CatalogContentSourceState = {
  /** Refers to the new state. */
  New: 'new',
  /** Refers to the on state. */
  On: 'on',
  /** Refers to the off state. */
  Off: 'off',
} as const;

export type CatalogContentSourceState = (typeof CatalogContentSourceState)[keyof typeof CatalogContentSourceState];

/** Defines what a registered source collects: the events of a publisher, or the listings of a marketplace site. */
export const CatalogContentSourceKind = {
  /** Refers to the events kind. */
  Events: 'events',
  /** Refers to the listings kind. */
  Listings: 'listings',
} as const;

export type CatalogContentSourceKind = (typeof CatalogContentSourceKind)[keyof typeof CatalogContentSourceKind];

/** One address a catalog entry reads: the platform it is on (`other`, `telegram`, …) and its URL. */
export interface CatalogContentSourceHostModel {
  readonly platformInstanceType: PlatformInstanceType;
  readonly url: string;
}

/** A source the entry set up on this instance: its id and its display name. */
export interface CatalogContentSourceSetUpModel {
  readonly contentSourceId: string;
  readonly name: string;
}

/**
 * Mirrors `CatalogContentSourceModel`: a registered source, keyed `ocharo.afisha`, and whether this instance runs it.
 */
export interface CatalogContentSourceModel {
  readonly key: string;
  /** The catalog the entry belongs to: `ocharo` or `marketplace`. */
  readonly catalog: string;
  readonly name: string;
  readonly description?: string | null;
  readonly type: CatalogContentSourceKind;
  readonly hosts: readonly CatalogContentSourceHostModel[];
  /** How many channels or searches turn on and off with the entry. */
  readonly channels: number;
  readonly status: CatalogContentSourceState;
  /** When the entry was last switched; omitted for an entry nobody switched. */
  readonly updatedAtUtc?: string | null;
  readonly updatedBy?: string | null;
  /** The sources the entry set up on this instance; empty while the entry is `new`. */
  readonly contentSources: readonly CatalogContentSourceSetUpModel[];
}

/** The body of the switch: turn the entry on or off. */
export interface CatalogContentSourceSwitch {
  readonly isTurnedOn: boolean;
}
