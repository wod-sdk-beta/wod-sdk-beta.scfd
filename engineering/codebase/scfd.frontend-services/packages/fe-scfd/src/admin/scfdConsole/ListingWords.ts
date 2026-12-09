import {
  type ListingMoney,
  type ListingProjection,
  type ListingCardSummary,
  PriceBasis,
  SpaceUse,
  OfferType,
  CommercialType,
} from '../../contracts';
import { CardPriceKind } from './CardPriceKind';

/** The schema id a listing extraction carries. @internal */
const ListingSchemaId = 'wow2.listing.v1';

/** The boundary between a lower-case and an upper-case letter. @internal */
const CamelCaseBoundary = /([a-z])([A-Z])/g;

/** A lower-case first letter. @internal */
const FirstLowerLetter = /^[a-z]/;

const NumberOf = new Intl.NumberFormat(undefined, { maximumFractionDigits: 6 });
/** Every stated decimal, thousands always grouped: a card price is never rounded. */
const AmountOf = new Intl.NumberFormat(undefined, { maximumFractionDigits: 20, useGrouping: true });
const CurrencyNames = new Intl.DisplayNames(undefined, { type: 'currency', fallback: 'code' });
/** OLX states USD prices in its own `UYE` (у.е.) code; its JSON-LD names the same amount USD. */
const CurrencyAliases: Readonly<Record<string, string>> = { UYE: 'USD' };
/** The suffixes a district name carries, which a card pill drops: Russian `район`, Uzbek `tumani`. */
const DistrictSuffix = /\s+(?:район|tumani)$/i;

/** The card's word for a price the source states with no number. */
export const NegotiableWord = 'Negotiable';

/**
 * The general category a Posts card labels a listing with, in place of its offer: listing summaries exist only for
 * housing, and publishers do not get the category wrong as they do rent or sale.
 */
export const ListingCategoryWord = 'real estate';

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

/**
 * A stored listing value as text. A capture's listing is stored unvalidated, so a key the contract types as text can
 * hold any JSON value: a non-empty string reads as itself, a number as its digits, anything else as unstated.
 */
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
  const withCurrency = (amount: number) => [NumberOf.format(amount), currency].filter(Boolean).join(' ');
  let text = textOf(value.raw)?.trim() || undefined;
  if (!text || currency) {
    if (isNumber(value.amount)) text = withCurrency(value.amount);
    else if (isNumber(value.min) && isNumber(value.max) && value.min <= value.max)
      text = `${NumberOf.format(value.min)}–${withCurrency(value.max)}`;
    else if (isNumber(value.min) && !isNumber(value.max)) text = `From ${withCurrency(value.min)}`;
    else if (isNumber(value.max) && !isNumber(value.min)) text = `Up to ${withCurrency(value.max)}`;
  }
  return text && [text, priceBasisOf(value.basis), textOf(period)].filter(Boolean).join(' / ');
}

/**
 * The card's price: one stated amount with a known currency, or `Negotiable` for a price with no number. A range or a
 * "from" price, and an amount with no currency, stay off the card; the post page keeps them.
 */
export function cardPriceOf(value?: ListingMoney, period?: string): CardPrice | undefined {
  if (!value) return undefined;
  if (!isNumber(value.amount))
    return isNumber(value.min) || isNumber(value.max)
      ? undefined
      : { kind: CardPriceKind.Negotiable, title: NegotiableWord };
  const currency = currencyCodeOf(value.currency);
  if (!currency) return undefined;
  const amount = AmountOf.format(value.amount);
  const per = [priceBasisOf(value.basis), period].filter(Boolean).join(' / ') || undefined;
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

/** The currency's name in the reader's language, such as `US Dollar`; an unknown code names itself. */
export function currencyNameOf(currency: string) {
  const code = currencyCodeOf(currency) ?? currency;
  try {
    return CurrencyNames.of(code) ?? code;
  } catch {
    return code;
  }
}

export function priceBasisOf(basis?: string) {
  return basis === PriceBasis.PerSquareMeter ? 'm²' : undefined;
}

export function floorOf(floor?: number, floors?: number) {
  if (isNumber(floor)) return isNumber(floors) ? `Floor ${floor} of ${floors}` : `Floor ${floor}`;
  return isNumber(floors) ? `${floors} building floors` : undefined;
}

export function areaOf(value?: number) {
  return isNumber(value) ? `${NumberOf.format(value)} m²` : undefined;
}

export function factsOf(listing: ListingCardSummary) {
  const { floor, buildingFloors, space } = listing;
  const floorConflict = isNumber(floor) && isNumber(buildingFloors) && floor > buildingFloors;
  const subtype = commercialTypeOf(space?.commercialType);
  return [
    space?.useType === SpaceUse.Commercial && subtype ? undefined : spaceUseOf(space?.useType),
    subtype,
    isNumber(listing.rooms) ? `${listing.rooms} ${listing.rooms === 1 ? 'room' : 'rooms'}` : undefined,
    areaOf(listing.totalAreaM2),
    wordOf(space?.level) ?? (floorConflict ? 'Check floor' : floorOf(floor, buildingFloors)),
  ].filter((item): item is string => !!item);
}

export function spaceUseOf(use?: string) {
  return use === SpaceUse.Mixed ? 'Mixed use' : wordOf(use);
}

export function commercialTypeOf(kind?: string) {
  return kind === CommercialType.FoodService ? 'Food service' : wordOf(kind);
}

export function listingOfferOf(transaction?: string) {
  switch (transaction) {
    case OfferType.Rent:
      return 'for rent';
    case OfferType.Sale:
      return 'for sale';
    case OfferType.Exchange:
      return 'for exchange';
    case OfferType.RentOrSale:
      return 'rent or sale';
    case OfferType.RentToOwn:
      return 'rent to own';
  }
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

export function wordOf(value: unknown) {
  return textOf(value)
    ?.replace(CamelCaseBoundary, '$1 $2')
    .replace(FirstLowerLetter, (letter) => letter.toUpperCase());
}

export function yearOf(year?: ListingProjection['property']['buildYear']) {
  if (!year) return undefined;
  const { from, to } = year;
  if (isNumber(from)) return isNumber(to) && to !== from ? `${from}–${to}` : String(from);
  return isNumber(to) ? `Through ${to}` : undefined;
}
