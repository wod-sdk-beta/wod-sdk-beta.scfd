import { type CatalogContentSourceModel, CatalogType } from '../../contracts';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { addressOf } from './WebAddresses';
import { dateOf } from './DateWords';

/** The catalog sections of Available, in order, each with its pill and its heading. @internal */
export const CatalogKinds: readonly {
  readonly kind: CatalogType;
  readonly pill: string;
  readonly heading: string;
}[] = [CatalogType.Events, CatalogType.Listings].map((kind) => ({
  kind,
  get pill() {
    return consoleTexts().sources.available.kinds[kind].pill;
  },
  get heading() {
    return consoleTexts().sources.available.kinds[kind].heading;
  },
}));

/** How many addresses a line names before it counts the rest. @internal */
const NamedHosts = 3;

/** The entry's addresses as a line: the first addresses, then `+2` for the rest. */
export function catalogHostsText(entry: Pick<CatalogContentSourceModel, 'hosts'>) {
  const addresses = entry.hosts.map((host) => addressOf(host.url));
  const named = addresses.slice(0, NamedHosts).join(', ');
  return addresses.length > NamedHosts ? `${named} +${addresses.length - NamedHosts}` : named;
}

/** The entry's channel count in words: `3 channels`. */
export function catalogChannelsText(entry: Pick<CatalogContentSourceModel, 'channels'>) {
  return consoleTexts().sources.available.channels(entry.channels);
}

/** Says when an off entry was turned off, as a pill label: `turned off 18 Nov 2026`, or `turned off`. */
export function catalogOffText(entry: Pick<CatalogContentSourceModel, 'updatedAtUtc'>) {
  const { off, offSince } = consoleTexts().sources.available;
  return entry.updatedAtUtc ? offSince(dateOf(entry.updatedAtUtc)) : off;
}

/** Whether the entry matches a lower-cased search over its name, key and addresses. */
export function catalogMatches(entry: CatalogContentSourceModel, query: string) {
  return (
    !query ||
    [entry.name, entry.key, ...entry.hosts.map((host) => host.url)].some((text) =>
      text.toLocaleLowerCase(consoleLocale()).includes(query),
    )
  );
}
