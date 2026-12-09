import { ProcessingPassType } from '../../contracts/WireVocabularies';
import { InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { AiBrandNames, aiModelLabel, resolveAiBrand } from '@wow-two-beta/fe/domain/aiBrands';
import {
  type ProcessedAnswerModel,
  type ProcessedEventSummary,
  type ProcessedEvidenceModel,
  type ProcessedExtractionModel,
  type ProcessedFlagModel,
  type ProcessedOccurrenceModel,
  type ProcessedPriceModel,
  type ProcessedTagsModel,
  AccessType,
  Certainty,
  ExtractionStatus,
  ExtractionUseCaseType,
  OfferType,
  ProcessedSubjectType,
} from '../../contracts';

import { commercialTypeOf, priceBasisOf, spaceUseOf, wordOf } from './ListingWords';

import { languageName } from './PostSourceSections';

import { agoOf, eventDatesOf } from './PostSourceWords';
import { MillisecondsPerSecond } from './TimeUnits';

import { LineKey } from './LineKey';

import { ExtractionFieldKey } from './ExtractionFieldKey';

/** The id of the stored rule that a section implies. @internal */
const SectionImpliedRule = 'section-implied@1';

/** The vendor prefix of a Claude model name. @internal */
const ClaudePrefix = /^claude-/;

/** A decimal part that is only zero. @internal */
const TrailingZeroDecimal = /\.0$/;

/** A cost below this is shown with four decimals (dollars). @internal */
const TinyCostDollars = 0.01;

/** The step a count is abbreviated by. @internal */
const Thousand = 1000;

/** Below this many thousands a count keeps one decimal. @internal */
const RoundedThousandsLimit = 10;

/** A brand's name as people write it: `Claude` for a Claude model, else the provider key as given. */
export function providerName(provider?: string, model?: string) {
  const brand = resolveAiBrand({ provider, model });
  return brand ? AiBrandNames[brand] : provider || 'Unknown provider';
}

/** A model id as a person reads it: `claude-haiku-5-5` reads `Claude Haiku 5.5`; an unknown id stays as given. */
export function modelLabel(model?: string) {
  return aiModelLabel(model);
}

/** What names an answer's mark: the model label led by the brand unless it already starts with it (`OpenAI GPT-5 mini`). */
export function markLabel(provider?: string, model?: string, rule?: string) {
  if (rule) return rule === SectionImpliedRule ? 'Section rule' : 'Rule-based';
  const brand = providerName(provider, model);
  const label = modelLabel(model);
  if (!label) return brand;
  return label.toLowerCase().startsWith(brand.toLowerCase()) ? label : `${brand} ${label}`;
}

/** A mark's reading: an image named by its label. The SDK pill declares neither attribute, so both pass as attributes. */
export function markAttrsOf(label: string): Record<string, string> {
  return { role: 'img', 'aria-label': label };
}

/** A model id without the family prefix a tooltip has no room for: `claude-haiku-5-5` reads `haiku-5-5`. */
export function shortModel(model?: string) {
  return model?.replace(ClaudePrefix, '');
}

/** A micro-USD cost in dollars, as short as its size allows: `$0.0003`, `$0.012`, `$1.25`. */
export function costText(costMicroUsd?: number) {
  if (costMicroUsd === undefined || costMicroUsd === null) return undefined;
  const dollars = costMicroUsd / 1_000_000;
  if (dollars === 0) return '$0';
  if (dollars < TinyCostDollars) return `$${dollars.toFixed(4)}`;
  if (dollars < 1) return `$${dollars.toFixed(3)}`;
  return `$${dollars.toFixed(2)}`;
}

/** A latency as `850ms` under a second, else `1.8s`. */
export function latencyText(latencyMs?: number) {
  if (latencyMs === undefined || latencyMs === null) return undefined;
  return latencyMs < MillisecondsPerSecond
    ? `${Math.round(latencyMs)}ms`
    : `${(latencyMs / MillisecondsPerSecond).toFixed(1)}s`;
}

/** A token count as short as its size allows: `186`, `1.4k`, `12k`. */
export function tokenCount(count: number) {
  if (count < Thousand) return String(count);
  const thousands = count / Thousand;
  return `${thousands < RoundedThousandsLimit ? thousands.toFixed(1).replace(TrailingZeroDecimal, '') : Math.round(thousands)}k`;
}

/** An answer's tokens, input and output together: `1.4k tok`; nothing when the inference log recorded none. */
export function tokensText(answer: ProcessedAnswerModel) {
  const { inputTokens, outputTokens } = answer;
  const known = [inputTokens, outputTokens].filter((count): count is number => typeof count === 'number');
  return known.length ? `${tokenCount(known.reduce((sum, count) => sum + count, 0))} tok` : undefined;
}

/** An answer's tokens split by direction, for a tooltip: `1,240 in · 186 out`. */
export function tokensDetail(answer: Pick<ProcessedAnswerModel, 'inputTokens' | 'outputTokens'>) {
  const format = new Intl.NumberFormat('en-US');
  return [
    typeof answer.inputTokens === 'number' ? `${format.format(answer.inputTokens)} in` : undefined,
    typeof answer.outputTokens === 'number' ? `${format.format(answer.outputTokens)} out` : undefined,
  ]
    .filter(Boolean)
    .join(' · ');
}

/** One answer's provenance in one line: `haiku-5-5 · $0.0003 · 1.8s · 1.4k tok · p2`. */
export function answerLine(answer: ProcessedAnswerModel) {
  if (answer.rule) return markLabel(undefined, undefined, answer.rule);
  return [
    shortModel(answer.model) ?? 'no model',
    costText(answer.costMicroUsd),
    latencyText(answer.latencyMs),
    tokensText(answer),
    answer.promptVersion !== undefined && answer.promptVersion !== null ? `p${answer.promptVersion}` : undefined,
  ]
    .filter(Boolean)
    .join(' · ');
}

/** When a card was last answered: the later of its tags' and extraction's answers. */
export function answeredAt(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel) {
  return [tags.answer.answeredAt, extraction?.answer.answeredAt]
    .filter((value): value is string => !!value)
    .sort()
    .at(-1);
}

/**
 * The brand mark tooltip's lines: one per answer, the pass named first — `tags haiku-5-5 · …`, `event haiku-5-5 · …` —
 * then when the card was last answered, `answered 3 hours ago`.
 */
export function provenanceLines(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel, now = new Date()) {
  const lines = [`tags ${answerLine(tags.answer)}`];
  if (extraction)
    lines.push(
      `${subjectTypeWords(extraction.useCaseType === ExtractionUseCaseType.ExtractListing ? ProcessedSubjectType.Listing : ProcessedSubjectType.Event)} ${answerLine(extraction.answer)}`,
    );
  const answered = answeredAt(tags, extraction);
  if (answered) lines.push(`answered ${agoOf(answered, now)}`);
  return lines;
}

/** Shows the model that tagged or extracted the post, or the stored rule for a rule-only card. */
export function cardAnswer(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel) {
  if (tags.answer.provider || tags.answer.model) return tags.answer;
  const extracted = extraction?.answer;
  return extracted?.provider || extracted?.model ? extracted : tags.answer;
}

/** The words of each subject type a tags answer names. @internal */
const SubjectTypeWords: Record<string, string> = {
  [ProcessedSubjectType.Event]: 'event',
  [ProcessedSubjectType.Listing]: 'listing',
  [ProcessedSubjectType.None]: 'other post',
  [ProcessedSubjectType.Unsure]: 'unsure',
};

/** The words of a tags answer's subject type. */
export function subjectTypeWords(type?: ProcessedSubjectType) {
  return type ? (SubjectTypeWords[type] ?? type) : 'no type';
}

/** The fields the model or the checks were unsure of, each once: tags first, then extraction. */
export function unsureFields(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel) {
  return [...new Set([...tags.flags, ...(extraction?.flags ?? [])].map((flag) => flag.field).filter(Boolean))];
}

/** The flags behind `unsureFields`, one per field: the field, why it is unsure and the value proposed for it. */
export function unsureFlags(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel) {
  const flags = new Map<string, { field: string; reason: string; proposed?: string }>();
  for (const flag of [...tags.flags, ...(extraction?.flags ?? [])]) {
    if (flag.field && !flags.has(flag.field))
      flags.set(flag.field, {
        field: flag.field,
        reason: flag.reason,
        ...(flag.proposed ? { proposed: flag.proposed } : {}),
      });
  }
  return [...flags.values()];
}

/** A price as `150,000 UZS`, a rent's period after a slash: `500 USD/month`; `free` without an amount. */
export function priceText(price?: ProcessedPriceModel, period = false) {
  if (!price) return undefined;
  const amount =
    price.amount === undefined || price.amount === null
      ? undefined
      : new Intl.NumberFormat('en-US', { maximumFractionDigits: 2 }).format(price.amount);
  const value = [amount, price.currency].filter(Boolean).join(' ');
  if (!value) return price.label;
  return [value, priceBasisOf(price.basisType), period ? price.label : undefined].filter(Boolean).join('/');
}

/** An occurrence's dates with how they are known: `21–23 Nov 2026 · stated`. */
export function occurrenceText(occurrence: ProcessedOccurrenceModel, now = new Date()) {
  const dates = eventDatesOf(occurrence.starts, occurrence.ends, now) ?? occurrence.starts;
  return [dates, occurrence.certaintyType].filter(Boolean).join(' · ') || undefined;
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
  const terms = [
    event.formatType,
    event.accessType && event.accessType !== AccessType.Unknown ? event.accessType : undefined,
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
    ...(languages ? [{ key: LineKey.Languages, text: `Event language · ${languages}` }] : []),
  ];
}

/** What each pass is called on the processed post's page. */
export const PassWords: Record<ProcessingPassType, string> = {
  [ProcessingPassType.PostTags]: 'Tags',
  [ProcessingPassType.ExtractEvent]: 'Event extraction',
  [ProcessingPassType.ExtractListing]: 'Listing extraction',
};

/** The words of each rental term an answer's evidence carries. @internal */
const RentalTermLabels = {
  deposit: 'Deposit',
  minimumStay: 'Minimum stay',
  advanceRent: 'Advance rent',
  utilities: 'Utilities',
} as const;

/** One labelled row of the extraction section: a field's value, how sure the answer is, its quotes and its unsure flags. */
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

/**
 * The extraction section's rows from a done answer: each extracted field as a label and a value, with the quotes the
 * answer keeps behind it and its unsure flags attached. A field the answer left empty has no row. Registration dates
 * and rental terms come from the evidence alone, which carries their value. Flags that name no row come back apart,
 * so no flag is lost.
 */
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
    add(ExtractionFieldKey.Price, 'Price', priceText(listing.price, listing.offerType === OfferType.Rent));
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

/** The words that name each field of a tags answer. @internal */
const TagFieldWords: Record<string, string> = {
  subjectType: 'Subject type',
  domains: 'Domains',
  topics: 'Topics',
  /** The service flags the field as `timeframe`; a model names it by the answer's property, `timeframeType`. */
  timeframe: 'Timeframe',
  timeframeType: 'Timeframe',
  about: 'About',
  titleEn: 'English title',
};

/** The flags of a tags answer, each with the words that name its field. */
export function tagFlagLabel(field: string) {
  return TagFieldWords[field] ?? field;
}

/** The class of a certainty's pill: a date the post states reads calm, an estimate or a conflict warns. */
export function certaintyTone(certainty?: string): InertPillVariant {
  if (certainty === Certainty.Estimated || certainty === Certainty.Conflict) return InertPillVariant.Warning;
  if (certainty === Certainty.Stated || certainty === Certainty.Present) return InertPillVariant.Success;
  return InertPillVariant.Neutral;
}

/** A run id short enough for a row: the inference id's first group, the whole id on hover. */
export function shortRunId(id?: string) {
  return id ? id.split('-')[0] : undefined;
}
