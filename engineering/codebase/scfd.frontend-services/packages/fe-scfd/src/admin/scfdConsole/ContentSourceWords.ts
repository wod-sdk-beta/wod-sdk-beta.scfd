/** The words the Sources area speaks (source, publisher, section, collection, subscriber), never engine terms. */

import { PlatformInstanceType, type ContentSourceReadMethod } from '../../contracts';

/** The platforms the icon draws as a social network (icon `social`). @internal */
const SocialTypes: readonly string[] = [
  PlatformInstanceType.WhatsApp,
  PlatformInstanceType.Facebook,
  PlatformInstanceType.YouTube,
  PlatformInstanceType.Threads,
  PlatformInstanceType.TikTok,
  PlatformInstanceType.X,
];

/** Defines how a source is read, as its icon shows it. */
export const ReadMethod = {
  /** Refers to the site method. */
  Site: 'site',
  /** Refers to the telegram method. */
  Telegram: 'telegram',
  /** Refers to the instagram method. */
  Instagram: 'instagram',
  /** Refers to the social method. */
  Social: 'social',
  /** Refers to the branch method. */
  Branch: 'branch',
} as const;

export type ReadMethod = (typeof ReadMethod)[keyof typeof ReadMethod];

/** Defines the view a gallery draws: a grid of cards or a bordered list of rows. */
export const GalleryView = {
  /** Refers to the cards view. */
  Cards: 'cards',
  /** Refers to the rows view. */
  Rows: 'rows',
} as const;

export type GalleryView = (typeof GalleryView)[keyof typeof GalleryView];

/** The lowercase labels in a source's reading and collection controls. */
export const ContentSourceControlLabels = {
  RunNow: 'run now',
  LastSuccessfulCollection: 'last successful collection',
  NextScheduledRun: 'next scheduled run',
  NoCollectionYet: 'no collection yet',
  NotScheduled: 'not scheduled',
  Scheduled: 'scheduled',
  Due: 'due',
  StartFailed: "couldn't start",
  StopFailed: "couldn't stop",
} as const;

/** The filter summary's words on the source lists: `12 of 40 sources`, `12 / 40` when narrow. */
export const ContentSourceListSummaryLabels = { match: '{matched} of {total} sources' } as const;

/** Counts a noun: `1 source`, `3 sources`. */
export function plural(count: number, word: string, many = `${word}s`) {
  return `${count} ${count === 1 ? word : many}`;
}

/** The venue and city stated in a collected post. */
export function contentSourcePostPlace(venue?: string, city?: string) {
  return [...new Set([venue?.trim(), city?.trim()].filter(Boolean))].join(' · ');
}

/** How a source on this platform is shown by its icon: its website, Telegram, Instagram or a social network. */
export function readMethodOf(platformInstanceType: string): ReadMethod {
  if (platformInstanceType === PlatformInstanceType.Telegram) return ReadMethod.Telegram;
  if (platformInstanceType === PlatformInstanceType.Instagram) return ReadMethod.Instagram;
  if (platformInstanceType === ReadMethod.Branch) return ReadMethod.Branch;
  if (SocialTypes.includes(platformInstanceType)) return ReadMethod.Social;
  return ReadMethod.Site;
}

/** The read method in words, for an icon's title. */
export const ReadMethodWords: Record<ReadMethod, string> = {
  site: 'read from its website',
  telegram: 'read from Telegram',
  instagram: 'read from Instagram',
  social: 'read from a social network',
  branch: 'a branch',
};

/** How the way a website is read sounds in an icon's title. */
export const ContentSourceReadMethodWords: Record<ContentSourceReadMethod, string> = {
  page: 'a page',
  sitemap: 'its sitemap',
  feed: 'a feed',
  api: 'an API',
};

/** An icon's title: the platform's words, and for a website how it is read: `read from its website, from a feed`. */
export function readMethodTitleOf(platformInstanceType: string, readMethod?: string) {
  const title = ReadMethodWords[readMethodOf(platformInstanceType)];
  const way =
    readMethod && readMethod in ContentSourceReadMethodWords
      ? ContentSourceReadMethodWords[readMethod as ContentSourceReadMethod]
      : '';
  return platformInstanceType === PlatformInstanceType.Other && way ? `${title}, from ${way}` : title;
}
