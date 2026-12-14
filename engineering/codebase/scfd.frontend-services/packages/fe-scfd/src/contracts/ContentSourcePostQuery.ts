import type { ContentSourcePostModel } from './ContentSourceOverviewModel';

/** Defines the order of a source's posts, each newest first: by posted, collected or deleted time. */
export const ContentSourcePostSortType = {
  /** Refers to the posted sort. */
  Posted: 'posted',
  /** Refers to the collected sort. */
  Collected: 'collected',
  /** Refers to the deleted sort. */
  Deleted: 'deleted',
} as const;

export type ContentSourcePostSortType = (typeof ContentSourcePostSortType)[keyof typeof ContentSourcePostSortType];

/** The sorts in their pill order; `posted` is the default and is never written to the address. */
export const ContentSourcePostSorts: readonly ContentSourcePostSortType[] = Object.values(ContentSourcePostSortType);

/** Defines the general filter keys every source answers, on the Posts and Processed tabs alike. */
export const ContentSourcePostFilterKey = {
  /** Refers to the type key. */
  Type: 'type',
  /** Refers to the section key. */
  Section: 'section',
  /** Refers to the language key. */
  Language: 'language',
  /** Refers to the availability key. */
  Availability: 'availability',
} as const;

export type ContentSourcePostFilterKey = (typeof ContentSourcePostFilterKey)[keyof typeof ContentSourcePostFilterKey];

/** The filter keys in the order the server returns their facets. */
export const ContentSourcePostFilterKeys: readonly ContentSourcePostFilterKey[] =
  Object.values(ContentSourcePostFilterKey);

/** Key → the values chosen for it: OR within a key, AND across keys; an empty or missing key filters nothing. */
export type ContentSourcePostFilters = Readonly<Partial<Record<string, readonly string[]>>>;

/** Holds the longest allowed post search length in characters. */
export const ContentSourcePostSearchMaxLength = 200;

/** The general query of a source's posts or processed posts: one shape for both tabs. */
export interface ContentSourcePostQuery {
  /** The text to find in a post's title or body. */
  readonly search?: string;
  readonly filters?: ContentSourcePostFilters;
  readonly sortType?: ContentSourcePostSortType;
  readonly limit?: number;
  readonly cursor?: string | null;
  /** Narrows the posts query to one post, for a post's own page. */
  readonly postId?: string;
}

/** A source's post filter as its capabilities declare it. */
export interface ContentSourcePostFilterDefinition {
  readonly key: string;
  readonly label: string;
  readonly options: readonly { readonly value: string; readonly label: string }[];
}

/** One option of a facet: how many posts it would match under the search and every other key's selection. */
export interface ContentSourcePostFacetOption {
  readonly value: string;
  readonly label: string;
  readonly count: number;
}

/** A filter key's options with their counts, over the search and every selection except its own. */
export interface ContentSourcePostFacet {
  readonly key: string;
  /** The facet's heading, when the server names it; the filter bar names the general keys itself. */
  readonly label?: string;
  readonly options: readonly ContentSourcePostFacetOption[];
}

/** One page of a general query's results, with the facts the filter bar reads. */
export interface ContentSourceFilteredPage<Item> {
  readonly items: readonly Item[];
  readonly nextCursor?: string | null;
  /** The posts the search and filters match, across every page. */
  readonly matched: number;
  /** Every post of the source (or every processed post) with no search and no filter. */
  readonly total: number;
  /** The filter keys the server did not know and ignored. */
  readonly ignored?: readonly string[];
  /** The facets of `type`, `section`, `language` and `availability`. */
  readonly facets: readonly ContentSourcePostFacet[];
  readonly defaultPageSize?: number;
  readonly maxPageSize?: number;
}

/** Mirrors the posts query's page. */
export type ContentSourcePostPage = ContentSourceFilteredPage<ContentSourcePostModel>;
