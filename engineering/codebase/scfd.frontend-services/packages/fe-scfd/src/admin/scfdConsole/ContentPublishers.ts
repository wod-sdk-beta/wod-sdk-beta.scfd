import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import type { ContentPublisherDto, ContentSourceOverviewModel } from '../../contracts';

import { consoleTexts } from './ConsoleLanguage';
import { contentSourceLastCollection } from './ContentSourcePresentation';
import { ContentSourceControlLabels } from './ContentSourceWords';
import { statusWords } from './RunWords';

/** The fewest days a publisher trend draws (days). @internal */
const MinTrendDays = 14;

/** One publisher on the Sources page, or `Other` for the sources filed under none. */
export interface GalleryPublisher {
  /** The publisher's id, or `other`. */
  readonly key: string;
  /** The element id its section carries, which its tile and the menu scroll to. */
  readonly elementId: string;
  /** The publisher's name, or `Other`. */
  readonly name: string;
  /** What the publisher is. */
  readonly description: string;
  /** The stored publisher; absent for `Other`. */
  readonly model?: ContentPublisherDto;
  /** Every source of the publisher. */
  readonly sources: readonly ContentSourceOverviewModel[];
}

/** The key of the last entry, the sources whose publisher is none or not known. */
export const OtherPublisherKey = 'other';

/** The element id of a publisher's section on the Sources page. */
export function publisherElementId(key: string) {
  return `publisher-${key}`;
}

/** Files sources under their publishers, the rest in a last entry: `Other`, or `All sources` with none read. */
export function galleryPublishersOf(
  publishers: readonly ContentPublisherDto[],
  sources: readonly ContentSourceOverviewModel[],
  arePublishersRead: boolean,
) {
  const known = new Set(publishers.map((publisher) => publisher.id));
  const result: GalleryPublisher[] = publishers.map((publisher) => ({
    key: publisher.id,
    elementId: publisherElementId(publisher.id),
    name: publisher.name,
    description: publisher.description,
    model: publisher,
    sources: sources.filter((source) => source.contentPublisherId === publisher.id),
  }));
  const other = sources.filter((source) => !source.contentPublisherId || !known.has(source.contentPublisherId));
  if (other.length) {
    const texts = consoleTexts().sources.publishers;
    result.push({
      key: OtherPublisherKey,
      elementId: publisherElementId(OtherPublisherKey),
      name: arePublishersRead ? texts.other : texts.all,
      description: arePublishersRead ? texts.otherDescription : texts.allDescription,
      sources: other,
    });
  }
  return result;
}

/** A publisher's 14-day trend: its sources' new posts summed per day. */
export function publisherTrendOf(sources: readonly ContentSourceOverviewModel[]) {
  const length = Math.max(MinTrendDays, ...sources.map((source) => source.newPostsDaily.length));
  return Array.from({ length }, (_, day) =>
    sources.reduce((sum, source) => {
      const offset = length - source.newPostsDaily.length;
      return sum + (day >= offset ? (source.newPostsDaily[day - offset] ?? 0) : 0);
    }, 0),
  );
}

/** The platforms of a publisher's sources, each once. */
export function publisherPlatformInstanceTypesOf(sources: readonly ContentSourceOverviewModel[]) {
  return [...new Set(sources.map((source) => source.platformInstanceType))];
}

/** The latest outcomes to surface beside a publisher's new post count, in priority order. @internal */
const PublisherStatuses = ['failed', 'interrupted', 'partial', 'cancelled', 'paused', 'running', 'queued'] as const;

/** A publisher's collection count and latest outcome. */
export function publisherCollectionState(sources: readonly ContentSourceOverviewModel[]): {
  text: string;
  tone: InertPillVariant;
} {
  const collected = sources.flatMap((source) => contentSourceLastCollection(source) ?? []);
  if (!collected.length) return { text: ContentSourceControlLabels.NoCollectionYet, tone: InertPillVariant.Dashed };
  const fresh = collected.reduce((sum, collection) => sum + collection.newPosts, 0);
  const { newCount, nothingNew } = consoleTexts().sources.publishers;
  const count = fresh ? newCount(fresh) : nothingNew;
  const status = PublisherStatuses.find((status) => collected.some((collection) => collection.status === status));
  return { text: status ? `${count} · ${statusWords(status)}` : count, tone: InertPillVariant.Outline };
}
