import type { ListingPeriodType, ListingTransactionType } from './WireVocabularies';
import type { ListingBuildYearRoleType, ListingPropertyType } from './WireVocabularies';

/** Housing fields shipped with a source's post list. */
export interface ContentSourceListingSummary {
  readonly propertyType?: ListingPropertyType;
  readonly rooms?: number;
  readonly totalAreaM2?: number;
  readonly floor?: number;
  readonly buildingFloors?: number;
  readonly city?: string;
  readonly district?: string;
  readonly transactionType?: ListingTransactionType;
  readonly periodType?: ListingPeriodType;
  readonly price?: ListingMoney;
}

/** Represents the listing facts a card draws: the wire summary, or the wider text of a processed answer. */
export type ListingCardSummary = Omit<
  ContentSourceListingSummary,
  'propertyType' | 'transactionType' | 'periodType' | 'price'
> & {
  readonly propertyType?: string;
  readonly transactionType?: string;
  readonly periodType?: string;
  readonly space?: ListingSpaceSummary;
  /** A processed answer's price also names its basis, such as `per-square-meter`. */
  readonly price?: ListingMoney & { readonly basisType?: string };
};

/** Advertised use, physical level and commercial subtype of the offered space. */
export interface ListingSpaceSummary {
  readonly useType?: string;
  readonly level?: string;
  readonly commercialType?: string;
}

/** Decimal amounts use the source's stated currency. */
export interface ListingMoney {
  readonly amount?: number;
  readonly min?: number;
  readonly max?: number;
  readonly currency?: string;
  readonly raw?: string;
}

/** The versioned housing extra of a resolved post. */
export interface ListingProjection {
  readonly schema: 'wod.listing.v1';
  readonly property: {
    readonly type?: ListingPropertyType;
    readonly marketSegmentType?: string;
    readonly constructionType?: string;
    readonly buildYear?: { readonly from?: number; readonly to?: number; readonly roleType: ListingBuildYearRoleType };
    readonly finishingType?: string;
    readonly renovationType?: string;
  };
  readonly unit: {
    readonly rooms?: number;
    readonly floor?: number;
    readonly buildingFloors?: number;
    readonly totalAreaM2?: number;
    readonly livingAreaM2?: number;
    readonly kitchenAreaM2?: number;
    readonly lotAreaM2?: number;
    readonly ceilingHeightM?: number;
    readonly bathroomArrangementType?: string;
    readonly bathroomsMin?: number;
    readonly furnishingType?: string;
    readonly layoutType?: string;
    readonly roomConnectivityType?: string;
  };
  readonly offers?: readonly ListingOffer[];
  readonly place?: {
    readonly city?: string;
    readonly district?: string;
    readonly address?: string;
    readonly latitude?: number;
    readonly longitude?: number;
  };
  readonly features?: readonly { readonly code: string; readonly scopeType: string; readonly isPresent: boolean }[];
  readonly publisher?: { readonly accountClassType?: string; readonly isVerified?: boolean };
  readonly qualityFlags?: readonly string[];
  readonly unknownValues?: readonly {
    readonly path: string;
    readonly sourcePath: string;
    readonly raw: string;
    readonly reason: string;
  }[];
}

export interface ListingOffer {
  readonly transactionType?: string;
  readonly periodType?: string;
  readonly price?: ListingMoney;
  readonly previousPrice?: ListingMoney;
  readonly isNegotiable?: boolean;
  readonly hasCommission?: boolean;
}
