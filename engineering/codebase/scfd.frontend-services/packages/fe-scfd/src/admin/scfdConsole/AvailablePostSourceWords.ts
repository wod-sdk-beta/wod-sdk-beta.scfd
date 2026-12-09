import { type CatalogPostSourceModel, CatalogPostSourceKind } from '../../contracts';
import { addressOf, dateOf, plural } from './PostSourceWords';

/**
 * The catalog sections of Available, in order, each with the pill and the heading a kind reads as. A pill is
 * lowercase like every pill label; the heading keeps its capital. @internal
 */
export const CatalogKinds: readonly {
  readonly kind: CatalogPostSourceKind;
  readonly pill: string;
  readonly heading: string;
}[] = [
  { kind: CatalogPostSourceKind.Events, pill: 'events', heading: 'Events' },
  { kind: CatalogPostSourceKind.Listings, pill: 'listings', heading: 'Listings' },
];

/** How many addresses a line names before it counts the rest. @internal */
const NamedHosts = 3;

/** The entry's addresses as a line: the first addresses, then `+2` for the rest. */
export function catalogHostsText(entry: Pick<CatalogPostSourceModel, 'hosts'>) {
  const addresses = entry.hosts.map((host) => addressOf(host.url));
  const named = addresses.slice(0, NamedHosts).join(', ');
  return addresses.length > NamedHosts ? `${named} +${addresses.length - NamedHosts}` : named;
}

/** The entry's channel count in words: `3 channels`. */
export function catalogChannelsText(entry: Pick<CatalogPostSourceModel, 'channels'>) {
  return plural(entry.channels, 'channel');
}

/** Says when an off entry was turned off, as a pill label: `turned off 18 Nov 2026`, or `turned off` when the date is unknown. */
export function catalogOffText(entry: Pick<CatalogPostSourceModel, 'updatedAtUtc'>) {
  return entry.updatedAtUtc ? `turned off ${dateOf(entry.updatedAtUtc)}` : 'turned off';
}

/** Whether the entry matches a lower-cased search over its name, key and addresses. */
export function catalogMatches(entry: CatalogPostSourceModel, query: string) {
  return (
    !query ||
    [entry.name, entry.key, ...entry.hosts.map((host) => host.url)].some((text) => text.toLowerCase().includes(query))
  );
}
