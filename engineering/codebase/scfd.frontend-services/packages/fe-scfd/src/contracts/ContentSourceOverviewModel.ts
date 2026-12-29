import type { PostDuplicateModel, PostStatus, RunStatus, RunTriggerType } from './EngineModels';
import type { ContentSourceListingSummary } from './ListingModels';
import type { FetchOutcomeType, PostType, RunReasonType } from './WireVocabularies';
import type { ContentSourceReadMethod, ContentSourceStatus, PlatformInstanceType, WorkType } from './RegistrationEnums';

/** Defines how a source is doing: a run in flight, a host or collection problem, collecting, or idle. */
export const ContentSourceCollectionStatus = {
  /** Refers to the collecting state. */
  Collecting: 'collecting',
  /** Refers to the healthy state. */
  Healthy: 'healthy',
  /** Refers to the needs attention state. */
  NeedsAttention: 'needsAttention',
  /** Refers to the idle state. */
  Idle: 'idle',
} as const;

export type ContentSourceCollectionStatus =
  (typeof ContentSourceCollectionStatus)[keyof typeof ContentSourceCollectionStatus];

/** Defines where a post event stands in time. */
export const EventTimingType = {
  /** Refers to the upcoming timing. */
  Upcoming: 'upcoming',
  /** Refers to the ongoing timing. */
  Ongoing: 'ongoing',
  /** Refers to the finished timing. */
  Finished: 'finished',
  /** Refers to the end unknown timing. */
  EndUnknown: 'endUnknown',
  /** Refers to the undated timing. */
  Undated: 'undated',
} as const;

export type EventTimingType = (typeof EventTimingType)[keyof typeof EventTimingType];

/** Mirrors the overview's newest capture run of a source or a section: when, how it ended and what it found. */
export interface ContentSourcePostFollowUpCaptureModel {
  readonly runId: string;
  readonly pipelineId: string;
  /** The run's kind; present on a section's last run. */
  readonly type?: WorkType;
  /** What queued the run. */
  readonly triggerType: RunTriggerType;
  /** The run's finish time in UTC, or its queue time in UTC while unfinished. */
  readonly at: string;
  readonly status: RunStatus;
  /** Why the run stopped, such as `pageLimit`. */
  readonly reasonType?: RunReasonType;
  /** Posts first seen in the run (`run.captured`). */
  readonly newPosts: number;
  /** Links the run found (`run.discovered`). */
  readonly found: number;
}

/** Mirrors one section of a source that a pipeline follows. */
export interface ContentSourceSectionModel {
  readonly pipelineId: string;
  /** The pipeline's display name; absent where it was never named. */
  readonly name?: string;
  /** The section's name as its source's reader declares it, in the reader's language; absent where it declares none. */
  readonly label?: string;
  /** The locale the source's reader declares for the section, such as `ru`. */
  readonly locale?: string;
  readonly url?: string;
  /** The pipeline is not paused and has an enabled capture schedule. */
  readonly isCollecting: boolean;
  /** The configured stage that a manual source run should queue. */
  readonly postFollowUpCaptureType?: WorkType;
  /** The work kind of the earliest enabled schedule. */
  readonly nextWorkType?: WorkType;
  readonly isPaused: boolean;
  /** The capture schedule's interval when capture is enabled. */
  readonly captureEvery?: string;
  /** The check schedule's interval when checks are enabled. */
  readonly checkEvery?: string;
  readonly maxPages?: number;
  readonly lastRun?: ContentSourcePostFollowUpCaptureModel;
  readonly nextDueAt?: string;
  /** Posts of the source that this section found before any other section did. */
  readonly posts: number;
  /** Active subscriptions on this section. */
  readonly subscribers: number;
}

/** Mirrors the newest refusal or challenge a source's host answered. */
export interface ContentSourceRefusalModel {
  readonly at: string;
  readonly outcomeType: FetchOutcomeType;
  readonly message?: string;
}

/** Mirrors how politely a source is read and whether its host is held back. */
export interface ContentSourceHealthModel {
  readonly hostKey: string;
  /** The gap between two page reads, in milliseconds. */
  readonly minDelayMs: number;
  readonly pausedUntil?: string;
  readonly pauseReasonType?: FetchOutcomeType;
  readonly consecutiveFailures: number;
  readonly lastRefusal?: ContentSourceRefusalModel;
}

/** Mirrors `ContentSourceOverviewModel`: one registered source as the console's Sources area shows it. */
export interface ContentSourceOverviewModel {
  readonly contentSourceId: string;
  /** The source's unique snake_case key. */
  readonly key: string;
  readonly name: string;
  /** The platform the source publishes on. */
  readonly platformInstanceType: PlatformInstanceType;
  /** The source's canonical address. */
  readonly url: string;
  /** The way the source is read. */
  readonly readMethod: ContentSourceReadMethod;
  /** Same-origin address of the source icon when a copy has been stored. */
  readonly faviconUrl?: string;
  /** Omitted when the source belongs to no publisher. */
  readonly contentPublisherId?: string;
  /** The catalog entry that set the source up; omitted or null for a source registered by hand. */
  readonly catalogKey?: string | null;
  readonly status: ContentSourceCollectionStatus;
  /** Whether this host loaded the source's package; false means nothing of the source runs here. */
  readonly isAvailable: boolean;
  /** Source master gate. */
  readonly contentSourceStatus: ContentSourceStatus;
  /** The newest capture run across the source's sections; omitted when none ran. */
  readonly lastPostFollowUpCapture?: ContentSourcePostFollowUpCaptureModel;
  /** The newest of those runs that succeeded, completed or partial; omitted before the first. */
  readonly lastSuccessfulPostFollowUpCapture?: ContentSourcePostFollowUpCaptureModel;
  /** The earliest next capture among enabled schedules of unpaused sections. */
  readonly nextPostFollowUpCaptureAt?: string;
  readonly postCount?: number;
  /** The posts with a completed tags answer, the unfiltered processed total. */
  readonly processedCount?: number;
  /** New posts per UTC day over 14 days, oldest first; the last entry is today. */
  readonly newPostsDaily: readonly number[];
  readonly sections: readonly ContentSourceSectionModel[];
  readonly health: ContentSourceHealthModel;
}

/** The longest publisher key, as `OrganizationKey.MaxLength` of the OMD contract (characters). */
export const ContentPublisherKeyMaxLength = 64;

/** Mirrors `ContentPublisherDto`: a publisher whose channels or branches are its sources. */
export interface ContentPublisherDto {
  readonly id: string;
  readonly key: string;
  readonly name: string;
  readonly description: string;
  /** The publisher's logo identifier in Files, if assigned. */
  readonly logoFileId?: string | null;
  /** When the publisher record was created. */
  readonly createdAt: string;
  /** When the publisher was last saved. */
  readonly updatedAt: string;
}

/** Sets the gap between two page reads of a source's host. */
export interface SetReadingPaceRequest {
  /** The minimum gap in milliseconds. */
  readonly minDelayMs: number;
}

/** Mirrors `ContentSourcePostModel`: one post of a source, newest first in its list. */
export interface ContentSourcePostModel {
  readonly postId: string;
  readonly title?: string;
  /** The `PostType`, such as `event` or `article`. */
  readonly type: PostType;
  readonly status: PostStatus;
  readonly revision: number;
  readonly firstSeenAt: string;
  readonly lastUpdatedAt: string;
  /** When the post went gone at its source; omitted while it is live. */
  readonly goneAt?: string;
  /** The section that first captured it. */
  readonly pipelineId?: string;
  /** The language stated by the post, when known. */
  readonly language?: string;
  /** The event start as stated. */
  readonly startsAt?: string;
  /** The event end as stated; omitted when the post states none. */
  readonly endsAt?: string;
  /** When the post itself was published at its source; omitted when its reader cannot tell. */
  readonly postedAt?: string;
  /** The link's URL. */
  readonly url?: string;
  /** A confirmed content match to a different external URL. */
  readonly duplicate?: PostDuplicateModel;
  /** The post's first image, as the source published it; omitted when it has none. */
  readonly imageUrl?: string;
  /** The post's images in order, including the full gallery for listings. */
  readonly imageUrls: readonly string[];
  /** Unresolved photo and phone capture issues on a post detail lookup. */
  readonly captureFlags?: readonly string[];
  /** Housing facts when SCFD recognizes the listing's source fields. */
  readonly listing?: ContentSourceListingSummary;
  /** The publisher category's key, a value of the section facet. */
  readonly publisherCategoryKey?: string;
  /** The publisher category's label, in the reader's language. */
  readonly publisherCategory?: string;
  readonly eventTimingType?: EventTimingType;
  readonly venue?: string;
  readonly city?: string;
}

/** Mirrors `PostRevisionModel`: one revision of a post and the top-level fields that changed. */
export interface PostRevisionModel {
  readonly revision: number;
  readonly at: string;
  /** `created` for the first revision; otherwise the changed `base` field names, such as `location`. */
  readonly updatedFields: readonly string[];
}
