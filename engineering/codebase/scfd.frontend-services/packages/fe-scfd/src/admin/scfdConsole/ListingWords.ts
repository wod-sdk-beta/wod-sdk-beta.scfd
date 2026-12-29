import {
  type ListingMoney,
  type ListingProjection,
  type ListingCardSummary,
  ListingPriceBasisType,
  ListingSpaceUseType,
} from '../../contracts';
import { CardPriceKind } from './CardPriceKind';
import { wordIn, wordsOfCode } from './CodeWords';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { formatNumber } from '../../to-extract/foundation/i18n/NumberFormatters';

/** The schema id a listing extraction carries. @internal */
const ListingSchemaId = 'wod.listing.v1';

/** The boundary between a lower-case and an upper-case letter. @internal */
const CamelCaseBoundary = /([a-z])([A-Z])/g;

/** A lower-case first letter. @internal */
const FirstLowerLetter = /^[a-z]/;

/** The most decimals a listing figure is written with, a card price aside. @internal */
const FigureFormat: Intl.NumberFormatOptions = { maximumFractionDigits: 6 };
/** Every stated decimal, thousands always grouped: a card price is never rounded. @internal */
const AmountFormat: Intl.NumberFormatOptions = { maximumFractionDigits: 20, useGrouping: true };
/** OLX states USD prices in its own `UYE` (у.е.) code; its JSON-LD names the same amount USD. */
const CurrencyAliases: Readonly<Record<string, string>> = { UYE: 'USD' };
/** The suffixes a district name carries, which a card pill drops: Russian `район`, Uzbek `tumani`. */
const DistrictSuffix = /\s+(?:район|tumani)$/i;

/** The words of a listing in the language shown. @internal */
const words = () => consoleTexts().subjects.listing;

/** The price a listing card can state exactly, or the word for a price stated with no number. */
export type CardPrice =
  | {
      readonly kind: typeof CardPriceKind.Amount;
      /** The ISO code, with OLX's `UYE` read as the USD it stands for. */
      readonly currency: string;
      /** The amount with grouped thousands and every stated decimal. */
      readonly amount: string;
      /** The basis and period after the amount, such as `m² / month`. */
      readonly per?: string;
      /** The whole price on one line, for the pill's `title`. */
      readonly title: string;
    }
  | { readonly kind: typeof CardPriceKind.Negotiable; readonly title: string };

/** One place pill on a card: the short text it shows and the full name it carries in `title`. */
export interface PlacePill {
  readonly key: 'district' | 'city';
  readonly text: string;
  readonly title: string;
}

function isNumber(value: unknown): value is number {
  return typeof value === 'number' && Number.isFinite(value);
}

/** A listing figure with the separators of the language shown. @internal */
const figureOf = (value: number) => formatNumber(value, consoleLocale(), FigureFormat);

/** A stored listing value as text: a string as itself, a number as its digits, anything else as unstated. */
export function textOf(value: unknown): string | undefined {
  if (isNumber(value)) return String(value);
  return typeof value === 'string' && value ? value : undefined;
}

export function listingOf(extra: unknown): ListingProjection | undefined {
  if (!extra || typeof extra !== 'object') return undefined;
  const candidate = extra as Partial<ListingProjection>;
  return candidate.schema === ListingSchemaId && candidate.property && candidate.unit
    ? (candidate as ListingProjection)
    : undefined;
}

export function listPriceOf(value?: ListingMoney, period?: string) {
  if (!value) return undefined;
  const currency = textOf(value.currency);
  const withCurrency = (amount: number) => [figureOf(amount), currency].filter(Boolean).join(' ');
  let text = textOf(value.raw)?.trim() || undefined;
  if (!text || currency) {
    if (isNumber(value.amount)) text = withCurrency(value.amount);
    else if (isNumber(value.min) && isNumber(value.max) && value.min <= value.max)
      text = `${figureOf(value.min)}–${withCurrency(value.max)}`;
    else if (isNumber(value.min) && !isNumber(value.max)) text = words().priceFrom(withCurrency(value.min));
    else if (isNumber(value.max) && !isNumber(value.min)) text = words().priceUpTo(withCurrency(value.max));
  }
  return text && [text, periodOf(period)].filter(Boolean).join(' / ');
}

/** The period a rent price covers, in words. @internal */
function periodOf(period: unknown) {
  const code = textOf(period);
  return code === undefined ? undefined : wordsOfCode(words().periods, code);
}

/** The card's price: one stated amount with a known currency, or `Negotiable` for a price with no number. */
export function cardPriceOf(value?: ListingCardSummary['price'], period?: string): CardPrice | undefined {
  if (!value) return undefined;
  if (!isNumber(value.amount))
    return isNumber(value.min) || isNumber(value.max)
      ? undefined
      : { kind: CardPriceKind.Negotiable, title: words().negotiable };
  const currency = currencyCodeOf(value.currency);
  if (!currency) return undefined;
  const amount = formatNumber(value.amount, consoleLocale(), AmountFormat);
  const per = [priceBasisOf(value.basisType), periodOf(period)].filter(Boolean).join(' / ') || undefined;
  return {
    kind: CardPriceKind.Amount,
    currency,
    amount,
    per,
    title: [`${amount} ${currency}`, per].filter(Boolean).join(' / '),
  };
}

/** The upper-case ISO code of a stated currency, with a provider alias read as the code it stands for. */
export function currencyCodeOf(currency?: string) {
  const code = currency?.trim().toUpperCase();
  return code ? (CurrencyAliases[code] ?? code) : undefined;
}

/** The name of a currency a card draws as a glyph, such as `US Dollar`; any other code names itself. */
export function currencyNameOf(currency: string) {
  const code = currencyCodeOf(currency) ?? currency;
  return wordIn(words().currencies, code) ?? code;
}

export function priceBasisOf(basis?: string) {
  return basis === ListingPriceBasisType.PerSquareMeter ? words().squareMetre : undefined;
}

export function floorOf(floor?: number, floors?: number) {
  if (isNumber(floor)) return isNumber(floors) ? words().floorOfFloors(floor, floors) : words().floor(floor);
  return isNumber(floors) ? words().buildingFloors(floors) : undefined;
}

export function areaOf(value?: number) {
  return isNumber(value) ? words().area(figureOf(value)) : undefined;
}

export function factsOf(listing: ListingCardSummary) {
  const { floor, buildingFloors, space } = listing;
  const floorConflict = isNumber(floor) && isNumber(buildingFloors) && floor > buildingFloors;
  const subtype = commercialTypeOf(space?.commercialType);
  return [
    space?.useType === ListingSpaceUseType.Commercial && subtype ? undefined : spaceUseOf(space?.useType),
    subtype,
    isNumber(listing.rooms) ? words().rooms(listing.rooms) : undefined,
    areaOf(listing.totalAreaM2),
    listingWordOf(space?.level, words().spaceLevels) ??
      (floorConflict ? words().checkFloor : floorOf(floor, buildingFloors)),
  ].filter((item): item is string => !!item);
}

export function spaceUseOf(use?: string) {
  return listingWordOf(use, words().spaceUses);
}

export function commercialTypeOf(kind?: string) {
  return listingWordOf(kind, words().commercialTypes);
}

/** A listing's offer in words; a transaction with no words of its own has none. */
export function listingOfferOf(transaction?: string) {
  return transaction ? wordIn(words().offers, transaction) : undefined;
}

export function placeOfListing(listing: Pick<ListingCardSummary, 'city' | 'district'>) {
  return [...new Set([textOf(listing.district), textOf(listing.city)].filter(Boolean))].join(' · ');
}

/** A district without its `район` / `tumani` suffix: `Мирабадский район` reads `Мирабадский`. */
export function districtNameOf(district?: string) {
  return district?.trim().replace(DistrictSuffix, '').trim() || undefined;
}

/** The district and the city as two pills, each only when stated, and the city once when both name the same place. */
export function placePillsOf(listing: Pick<ListingCardSummary, 'city' | 'district'>): PlacePill[] {
  const district = districtNameOf(listing.district);
  const city = listing.city?.trim() || undefined;
  return [
    district ? { key: 'district' as const, text: district, title: listing.district!.trim() } : undefined,
    city && city !== district ? { key: 'city' as const, text: city, title: city } : undefined,
  ].filter((pill): pill is PlacePill => !!pill);
}

/** A code's own words with a capital first letter: `newBuild` reads `New Build`. @internal */
function capitalisedWordsOf(code: string) {
  return code.replace(CamelCaseBoundary, '$1 $2').replace(FirstLowerLetter, (letter) => letter.toUpperCase());
}

/** A stored value in its vocabulary's word, else the code's own words; nothing for a value with no text. */
export function listingWordOf(value: unknown, vocabulary: Readonly<Record<string, string>>) {
  const code = textOf(value);
  return code === undefined ? undefined : (wordIn(vocabulary, code) ?? capitalisedWordsOf(code));
}

/** A property type or a space level in words, else the code's own words. */
export function wordOf(value: unknown) {
  const { propertyTypes, spaceLevels } = words();
  return listingWordOf(value, { ...propertyTypes, ...spaceLevels });
}

export function yearOf(year?: ListingProjection['property']['buildYear']) {
  if (!year) return undefined;
  const { from, to } = year;
  if (isNumber(from)) return isNumber(to) && to !== from ? `${from}–${to}` : String(from);
  return isNumber(to) ? words().builtThrough(to) : undefined;
}
