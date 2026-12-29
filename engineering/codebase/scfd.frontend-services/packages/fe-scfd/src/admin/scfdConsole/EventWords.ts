import {
  type ProcessedEventSummary,
  type ProcessedOccurrenceModel,
  type ProcessedPriceModel,
  EventAccessType,
} from '../../contracts';
import { wordsOfCode } from './CodeWords';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { languageName } from './ContentSourceSections';
import { eventDatesOf } from './DateWords';
import { LineKey } from './LineKey';
import { priceBasisOf } from './ListingWords';
import { formatNumber } from '../../to-extract/foundation/i18n/NumberFormatters';

/** The words of an event in the language shown. @internal */
const words = () => consoleTexts().subjects.event;

/** A price as `150,000 UZS`, a rent's period after a slash: `500 USD/month`; `free` without an amount. */
export function priceText(price?: ProcessedPriceModel, period = false) {
  if (!price) return undefined;
  const amount =
    price.amount === undefined || price.amount === null
      ? undefined
      : formatNumber(price.amount, consoleLocale(), { maximumFractionDigits: 2 });
  const value = [amount, price.currency].filter(Boolean).join(' ');
  if (!value) return price.label;
  return [value, priceBasisOf(price.basisType), period ? price.label : undefined].filter(Boolean).join('/');
}

/** An occurrence's dates with how they are known: `21–23 Nov 2026 · stated`. */
export function occurrenceText(occurrence: ProcessedOccurrenceModel, now = new Date()) {
  const dates = eventDatesOf(occurrence.starts, occurrence.ends, now) ?? occurrence.starts;
  const certainty = occurrence.certaintyType && wordsOfCode(words().certainties, occurrence.certaintyType);
  return [dates, certainty].filter(Boolean).join(' · ') || undefined;
}

/** A place from its parts, smallest first. */
export function placeText(...parts: (string | undefined)[]) {
  return parts.filter((part) => part && part.trim()).join(', ') || undefined;
}

/** One line of an extraction summary: its key and its text. */
export interface EventLine {
  readonly key: LineKey;
  readonly text: string;
}

/** The lines an event's summary shows: name and edition, dates, place, then format, access and prices. */
export function eventLines(event: ProcessedEventSummary, now = new Date()): EventLine[] {
  const name = [event.name, event.editionLabel].filter(Boolean).join(' · ');
  const dates = event.occurrences.map((occurrence) => occurrenceText(occurrence, now)).filter(Boolean);
  const { formats, access, language } = words();
  const terms = [
    event.formatType && wordsOfCode(formats, event.formatType),
    event.accessType && event.accessType !== EventAccessType.Unknown
      ? wordsOfCode(access, event.accessType)
      : undefined,
    ...event.prices.map((price) => [priceText(price), price.label].filter(Boolean).join(' ')),
  ].filter(Boolean);
  const languages = event.languages?.map(languageName).join(', ');
  return [
    ...(name ? [{ key: LineKey.Name, text: name }] : []),
    ...(dates.length ? [{ key: LineKey.Dates, text: dates.join('; ') }] : []),
    ...(placeText(event.venue, event.city, event.country)
      ? [{ key: LineKey.Place, text: placeText(event.venue, event.city, event.country)! }]
      : []),
    ...(terms.length ? [{ key: LineKey.Terms, text: terms.join(' · ') }] : []),
    ...(languages ? [{ key: LineKey.Languages, text: language(languages) }] : []),
  ];
}
