import {
  type ProcessedEvidenceModel,
  type ProcessedExtractionModel,
  type ProcessedFlagModel,
  ExtractionStatus,
  ListingOfferType,
} from '../../contracts';
import { languageName } from './ContentSourceSections';
import { eventDatesOf } from './DateWords';
import { placeText, priceText } from './EventWords';
import { ExtractionFieldKey } from './ExtractionFieldKey';
import { commercialTypeOf, spaceUseOf, wordOf } from './ListingWords';

/** The words of each rental term an answer's evidence carries. @internal */
const RentalTermLabels = {
  deposit: 'Deposit',
  minimumStay: 'Minimum stay',
  advanceRent: 'Advance rent',
  utilities: 'Utilities',
} as const;

/** One labelled row of the extraction section: a field's value, certainty, quotes and unsure flags. */
export interface ExtractionRow {
  /** The field's JSON path, as the flags and the evidence name it. */
  readonly key: string;
  readonly label: string;
  readonly value: string;
  /** `stated` or `estimated` for a date, `present`, `absent` or `conflict` for a rental term. */
  readonly certainty?: string;
  /** The verbatim quotes the answer keeps behind the value. */
  readonly quotes: readonly string[];
  /** The flags that name this field or one beneath it. */
  readonly flags: readonly ProcessedFlagModel[];
}

/** Whether a flag's JSON path names `key` or a field beneath it: `occurrences[0].ends` is beneath `occurrences[0]`. */
function flagNames(field: string, key: string) {
  return field === key || field.startsWith(`${key}.`) || field.startsWith(`${key}[`);
}

/** The extraction rows of a done answer, each with its quotes and unsure flags; flags with no row come apart. */
export function extractionRows(
  extraction: ProcessedExtractionModel,
  evidence: readonly ProcessedEvidenceModel[],
  now = new Date(),
): { rows: ExtractionRow[]; strayFlags: ProcessedFlagModel[] } {
  const quoted = new Map(evidence.map((entry) => [entry.field, entry]));
  const rows: ExtractionRow[] = [];
  const add = (key: string, label: string, value?: string, certainty?: string) => {
    if (!value) return;
    const entry = quoted.get(key);
    const sure = certainty ?? entry?.certaintyType;
    rows.push({ key, label, value, ...(sure ? { certainty: sure } : {}), quotes: entry?.quotes ?? [], flags: [] });
  };
  const numbered = (label: string, index: number, count: number) => (count > 1 ? `${label} ${index + 1}` : label);

  const event = extraction.status === ExtractionStatus.Done ? extraction.event : undefined;
  if (event) {
    add(ExtractionFieldKey.Name, 'Name', [event.name, event.editionLabel].filter(Boolean).join(' · '));
    if (event.originalName && event.originalName !== event.name)
      add(ExtractionFieldKey.OriginalName, 'Original name', event.originalName);
    event.occurrences.forEach((occurrence, index) =>
      add(
        `${ExtractionFieldKey.Occurrences}[${index}]`,
        numbered('Dates', index, event.occurrences.length),
        eventDatesOf(occurrence.starts, occurrence.ends, now) ?? occurrence.starts,
        occurrence.certaintyType,
      ),
    );
    add(ExtractionFieldKey.Place, 'Place', placeText(event.venue, event.city, event.country));
    add(ExtractionFieldKey.Format, 'Format', event.formatType);
    add(ExtractionFieldKey.Access, 'Access', event.accessType);
    event.prices.forEach((price, index) =>
      add(
        `${ExtractionFieldKey.Prices}[${index}]`,
        numbered('Price', index, event.prices.length),
        [priceText(price), price.label].filter(Boolean).join(' '),
      ),
    );
    add(
      ExtractionFieldKey.RegistrationOpens,
      'Registration opens',
      quoted.get(ExtractionFieldKey.RegistrationOpens)?.value,
    );
    add(
      ExtractionFieldKey.RegistrationDeadline,
      'Registration deadline',
      quoted.get(ExtractionFieldKey.RegistrationDeadline)?.value,
    );
    add(ExtractionFieldKey.Status, 'Status', event.status);
    add(ExtractionFieldKey.Languages, 'Event language', event.languages?.map(languageName).join(', '));
  }
  const listing = extraction.status === ExtractionStatus.Done ? extraction.listing : undefined;
  if (listing) {
    add(ExtractionFieldKey.OfferType, 'Offer', listing.offerType);
    add(ExtractionFieldKey.PropertyType, 'Property', wordOf(listing.propertyType));
    add(ExtractionFieldKey.SpaceUse, 'Advertised use', spaceUseOf(listing.space?.useType));
    add(ExtractionFieldKey.SpaceCommercialType, 'Commercial type', commercialTypeOf(listing.space?.commercialType));
    add(ExtractionFieldKey.SpaceLevel, 'Level', wordOf(listing.space?.level));
    add(ExtractionFieldKey.Price, 'Price', priceText(listing.price, listing.offerType === ListingOfferType.Rent));
    if (listing.rooms !== undefined && listing.rooms !== null)
      add(ExtractionFieldKey.Rooms, 'Rooms', String(listing.rooms));
    if (listing.areaM2 !== undefined && listing.areaM2 !== null)
      add(ExtractionFieldKey.AreaM2, 'Area', `${listing.areaM2} m²`);
    add(ExtractionFieldKey.Location, 'Location', placeText(listing.district, listing.city));
    for (const [term, label] of Object.entries(RentalTermLabels)) {
      const path = `${ExtractionFieldKey.RentalTerms}.${term}`;
      const entry = quoted.get(path);
      add(path, label, entry?.value ?? entry?.certaintyType);
    }
  }

  const strayFlags: ProcessedFlagModel[] = [];
  const attached = rows.map((row) => ({ ...row, flags: [] as ProcessedFlagModel[] }));
  for (const flag of extraction.flags) {
    const row = attached.find((candidate) => flagNames(flag.field, candidate.key));
    if (row) row.flags.push(flag);
    else strayFlags.push(flag);
  }
  return { rows: attached, strayFlags };
}
