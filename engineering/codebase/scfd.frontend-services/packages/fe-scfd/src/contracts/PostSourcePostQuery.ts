import type { PostSourcePostModel } from './PostSourceOverviewModel';

/**
 * Defines the order of a source's posts, each newest first: `posted` is the publisher's date, falling back to first
 * collected; `collected` is first collected; `deleted` is the time a post went gone, with live posts after the gone
 * ones.
 */
export const PostSourcePostSortType = {
  /** Refers to the posted sort. */
  Posted: 'posted',
  /** Refers to the collected sort. */
  Collected: 'collected',
  /** Refers to the deleted sort. */
  Deleted: 'deleted',
} as const;

export type PostSourcePostSortType = (typeof PostSourcePostSortType)[keyof typeof PostSourcePostSortType];

/** The sorts in their pill order; `posted` is the default and is never written to the address. */
export const PostSourcePostSorts: readonly PostSourcePostSortType[] = Object.values(PostSourcePostSortType);

/** Defines the general filter keys every source answers, on the Posts and Processed tabs alike. */
export const PostSourcePostFilterKey = {
  /** Refers to the type key. */
  Type: 'type',
  /** Refers to the section key. */
  Section: 'section',
  /** Refers to the language key. */
  Language: 'language',
  /** Refers to the availability key. */
  Availability: 'availability',
} as const;

export type PostSourcePostFilterKey = (typeof PostSourcePostFilterKey)[keyof typeof PostSourcePostFilterKey];

/** The filter keys in the order the server returns their facets. */
export const PostSourcePostFilterKeys: readonly PostSourcePostFilterKey[] = Object.values(PostSourcePostFilterKey);

/**
 * Key → the values chosen for it. Values in one key are OR (any of); keys are AND. An empty list or a missing key
 * means no filter; an unknown key is ignored by the server and echoed back in the page's `ignored`.
 */
export type PostSourcePostFilters = Readonly<Partial<Record<string, readonly string[]>>>;

/** Holds the longest allowed post search length in characters. */
export const PostSourcePostSearchMaxLength = 200;

/** The general query of a source's posts or processed posts: one shape for both tabs. */
export interface PostSourcePostQuery {
  /** The text to find in a post's title or body. */
  readonly search?: string;
  readonly filters?: PostSourcePostFilters;
  readonly sortType?: PostSourcePostSortType;
  readonly limit?: number;
  readonly cursor?: string | null;
  /** Narrows the posts query to one post, for a post's own page. */
  readonly postId?: string;
}

/** A source's post filter as its capabilities declare it. */
export interface PostSourcePostFilterDefinition {
  readonly key: string;
  readonly label: string;
  readonly options: readonly { readonly value: string; readonly label: string }[];
}

/** One option of a facet: how many posts it would match under the search and every other key's selection. */
export interface PostSourcePostFacetOption {
  readonly value: string;
  readonly label: string;
  readonly count: number;
}

/**
 * A filter key's options with their counts. A facet counts the search and every selection except its own; zero-count
 * options stay, in a fixed order, and a selected option is always present.
 */
export interface PostSourcePostFacet {
  readonly key: string;
  /** The facet's heading, when the server names it; the filter bar names the general keys itself. */
  readonly label?: string;
  readonly options: readonly PostSourcePostFacetOption[];
}

/** One page of a general query's results, with the facts the filter bar reads. */
export interface PostSourceFilteredPage<Item> {
  readonly items: readonly Item[];
  readonly nextCursor?: string | null;
  /** The posts the search and filters match, across every page. */
  readonly matched: number;
  /** Every post of the source (or every processed post) with no search and no filter. */
  readonly total: number;
  /** The filter keys the server did not know and ignored. */
  readonly ignored?: readonly string[];
  /** The facets of `type`, `section`, `language` and `availability`. */
  readonly facets: readonly PostSourcePostFacet[];
  readonly defaultPageSize?: number;
  readonly maxPageSize?: number;
}

/** Mirrors the posts query's page. */
export type PostSourcePostPage = PostSourceFilteredPage<PostSourcePostModel>;
