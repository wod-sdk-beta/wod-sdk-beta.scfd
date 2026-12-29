import { formatNumber } from '../../../../to-extract/foundation/i18n/NumberFormatters';
import { UiLanguageNames } from '../../../../to-extract/foundation/i18n/UiLanguage';

/** A count grouped as the source header prints it, with its noun: `1,901 new posts`. @internal */
const counted = (count: number, noun: string) =>
  `${formatNumber(count, UiLanguageNames.en.tag)} ${count === 1 ? noun : `${noun}s`}`;

/** A word that reads the same after every count; a language that counts it gives its own function. */
export function anyCount(word: string): (count: number) => string {
  return () => word;
}

/** Contains the English words of posts, their filters, revisions and the activity grid. */
export const EnglishPosts = {
  /** A post with no title. */
  untitled: 'Untitled post',
  /** Why a post has no working link out, on its card and its page. */
  unavailable: { removed: 'Removed from the source', noLink: 'No link to the original' },
  /** The lower-case pills a post wears. */
  pills: { removed: 'removed', duplicate: 'duplicate' },
  /** A post's kind, by its code; one not listed reads as its code in words. */
  kinds: {
    event: 'event',
    article: 'article',
    news: 'news',
    post: 'post',
    offer: 'offer',
    listing: 'listing',
    ad: 'ad',
    promo: 'promo',
    discussion: 'discussion',
    other: 'other',
  },
  /** One of a post's dates with how long ago it was, on a pill and in a row. */
  dates: {
    posted: (ago: string) => `Posted ${ago}`,
    collected: (ago: string) => `Collected ${ago}`,
    updated: (ago: string) => `Updated ${ago}`,
    removed: (ago: string) => `Removed ${ago}`,
  },
  /** Whether a row's event is still on. */
  eventStatuses: { ongoing: 'ongoing', finished: 'finished', endUnknown: 'end unknown' },
  /** The button that opens a post at its source. */
  original: {
    open: 'Open the original',
    suspect: 'Open the original — the last check could not confirm it is still there',
    openOf: (title: string) => `Open the original of ${title}`,
    openOfThis: 'Open the original of this post',
  },
  photos: {
    title: 'Photos',
    alt: (number: number) => `Photo ${number}`,
    fullUnavailable: 'Full-size photo unavailable',
    unavailable: 'Photo unavailable',
    loading: 'Loading photo…',
  },
  /** The accessible name of the strip of new posts per day. */
  trend: (days: number, total: number) => `New posts over ${days} days, ${total} in all`,
  filters: {
    label: 'Filter posts',
    search: 'Search posts',
    searchPlaceholder: "Search this source's posts",
    facets: { type: 'Type', section: 'Section', language: 'Language', availability: 'Availability' },
    sort: 'Sort posts',
    sorts: { posted: 'Posted', collected: 'Collected', deleted: 'Deleted' },
    anyType: 'Any type',
    anyLanguage: 'Any language',
    remove: (filter: string) => `Remove ${filter} filter`,
    /** The count beside the filters; the filter summary puts the two numbers in. */
    match: '{matched} of {total}',
    open: 'Filters',
    clear: 'Clear',
  },
  /** A source's Posts tab. */
  list: {
    title: 'Posts',
    columns: { post: 'Post', kind: 'Kind', section: 'Collection section', dates: 'Dates' },
    refresh: 'Refresh posts',
    noMatch: 'No post matches',
    none: 'No posts yet',
    noneNote: 'They appear after the first collection.',
    unavailable: "Could not load this source's posts",
    showMore: 'Show more',
    loaded: (loaded: number, total: number) => `${loaded} of ${total} posts loaded`,
    openListing: 'Open listing',
    photosOf: 'Photos of this post',
    imageUnavailable: 'Image unavailable',
  },
  /** A read of the list that failed, in a notice. */
  loadFailures: {
    first: "Could not load this source's posts.",
    more: 'Could not load more posts.',
    update: 'Could not update posts.',
  },
  /** The page of one post. */
  post: {
    label: 'Post',
    back: (source: string) => `Posts of ${source}`,
    backUnnamed: 'Posts of the source',
    loading: 'Reading the post…',
    read: { post: 'This post', facts: 'Some of this post’s facts', revisions: 'The revisions' },
    notFound: 'Post not found',
    notFoundNote: 'This post is not among the posts you can see.',
    openProcessed: 'Open the processed post',
    removedNote: 'Removed from the source: its last check found no live link. SCFD keeps the post as it was collected.',
    removedSinceNote: (ago: string) =>
      `Removed from the source ${ago}: its last check found no live link. SCFD keeps the post as it was collected.`,
    summary: 'Post summary',
    place: 'Place',
    capture: 'Capture',
    originalId: 'Original post ID',
    timestamps: {
      published: 'Published',
      firstSeen: 'First seen',
      lastCaptured: 'Last captured',
      lastChecked: 'Last checked',
      removed: 'Removed',
    },
    issues: 'Capture issues',
    photosMissing: 'Photos missing from capture',
    galleryIncomplete: 'Gallery incomplete',
    photoCopyFailed: 'photo copy failed',
    phoneReveal: 'phone needs manual reveal',
    viewPhone: 'View phone on OLX',
    revisions: 'Revisions',
    revision: (number: number) => `Revision ${number}`,
    revisionBeforeHistory: (number: number) => `Revision ${number} · collected before revisions were kept.`,
    capturedText: 'Captured text',
  },
  /** What a revision of a post changed. */
  revisions: {
    none: 'no recorded change',
    first: 'first collection',
    changed: (fields: string) => `${fields} changed`,
    /** The last two of the changed fields. */
    and: (head: string, last: string) => `${head} and ${last}`,
    /** The part of a post a changed field names; one not listed reads as its code in words. */
    fields: {
      title: 'the title',
      text: 'the text',
      type: 'the kind',
      formatType: 'the format',
      author: 'the author',
      prices: 'the offers',
      postedAt: 'the posted date',
      dates: 'the dates',
      location: 'the place',
      contacts: 'the contacts',
      media: 'the images',
      links: 'the links',
      sourceTags: 'the tags',
      tags: 'the tags',
      language: 'the language',
      extras: 'other details',
    },
  },
  /** The grid of a source's runs and new posts per day. */
  activity: {
    title: 'Activity per day',
    read: 'The activity',
    grid: (from: string, to: string) => `Runs and new posts per day, ${from} to ${to}`,
    open: 'Open',
    /** The words after a day's count: `3 post preview capture`, `1 failed`, `+40 new`. */
    figures: {
      postPreviewCapture: anyCount('post preview capture'),
      postFollowUpCapture: anyCount('post followup capture'),
      postContentProcessing: anyCount('post content processing'),
      failed: anyCount('failed'),
      new: anyCount('new'),
    },
    /** The window's totals over the grid. */
    totals: {
      weeks: (count: number) => counted(count, 'week'),
      runs: (count: number) => counted(count, 'run'),
      failed: (count: number) => `${formatNumber(count, UiLanguageNames.en.tag)} failed`,
      newPosts: (count: number) => counted(count, 'new post'),
    },
  },
};

/** The shape every language of these texts has. */
export type PostsTexts = typeof EnglishPosts;
