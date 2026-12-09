import type { PostSourceFamily } from './RegistrationEnums';

/** Defines where an instance stands with one registered source: `new` was never turned on, `on` collects, `off` was turned off. */
export const CatalogPostSourceState = {
  /** Refers to the new state. */
  New: 'new',
  /** Refers to the on state. */
  On: 'on',
  /** Refers to the off state. */
  Off: 'off',
} as const;

export type CatalogPostSourceState = (typeof CatalogPostSourceState)[keyof typeof CatalogPostSourceState];

/** Defines what a registered source collects: the events of a publisher, or the listings of a marketplace site. */
export const CatalogPostSourceKind = {
  /** Refers to the events kind. */
  Events: 'events',
  /** Refers to the listings kind. */
  Listings: 'listings',
} as const;

export type CatalogPostSourceKind = (typeof CatalogPostSourceKind)[keyof typeof CatalogPostSourceKind];

/** One address a catalog entry reads: how it is read (`site`, `telegram`, …) and its handle. */
export interface CatalogPostSourceHostModel {
  readonly family: PostSourceFamily;
  readonly handle: string;
}

/** A source the entry set up on this instance: its id and its display name. */
export interface CatalogPostSourceSetUpModel {
  readonly postSourceId: string;
  readonly name: string;
}

/**
 * Mirrors `CatalogPostSourceModel`: one source the image registers — a publisher or a site — with whether this instance
 * turned it on. Operators read the whole catalog; the key names the entry, such as `ocharo.afisha`.
 */
export interface CatalogPostSourceModel {
  readonly key: string;
  /** The catalog the entry belongs to: `ocharo` or `marketplace`. */
  readonly catalog: string;
  readonly name: string;
  readonly description?: string | null;
  readonly type: CatalogPostSourceKind;
  readonly hosts: readonly CatalogPostSourceHostModel[];
  /** How many channels or searches turn on and off with the entry. */
  readonly channels: number;
  readonly status: CatalogPostSourceState;
  /** When the entry was last switched; omitted for an entry nobody switched. */
  readonly updatedAtUtc?: string | null;
  readonly updatedBy?: string | null;
  /** The sources the entry set up on this instance; empty while the entry is `new`. */
  readonly postSources: readonly CatalogPostSourceSetUpModel[];
}

/** The body of the switch: turn the entry on or off. */
export interface CatalogPostSourceSwitch {
  readonly isTurnedOn: boolean;
}
