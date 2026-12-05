import type { PostDuplicateModel, PostState, RunTrigger } from './EngineModels';
import type { PostSourceListingSummary } from './ListingModels';
import type { FetchOutcome, PostKind, RunReason } from './WireVocabularies';
import type {
  ModelProcessingMode,
  PostSourcePermission,
  PostSourceFamily,
  PostSourceState,
  WorkKind,
} from './RegistrationEnums';

/** Defines how a source is doing, as the overview decides it: a run in flight, a host or collection problem, collecting, or idle. */
export const PostSourceOverviewState = {
  /** Refers to the collecting state. */
  Collecting: 'collecting',
  /** Refers to the healthy state. */
  Healthy: 'healthy',
  /** Refers to the needs attention state. */
  NeedsAttention: 'needsAttention',
  /** Refers to the idle state. */
  Idle: 'idle',
} as const;

export type PostSourceOverviewState = (typeof PostSourceOverviewState)[keyof typeof PostSourceOverviewState];

/** Defines the statuses a collection summary reports. */
export const PostSourcePostFollowUpCaptureStatus = {
  /** Refers to the completed status. */
  Completed: 'completed',
  /** Refers to the partial status. */
  Partial: 'partial',
  /** Refers to the failed status. */
  Failed: 'failed',
  /** Refers to the cancelled status. */
  Cancelled: 'cancelled',
  /** Refers to the running status. */
  Running: 'running',
  /** Refers to the queued status. */
  Queued: 'queued',
} as const;

export type PostSourcePostFollowUpCaptureStatus =
  (typeof PostSourcePostFollowUpCaptureStatus)[keyof typeof PostSourcePostFollowUpCaptureStatus];

/** Mirrors the overview's newest capture run of a source or a section: when, how it ended and what it found. */
/** Defines where a post event stands in time. */
export const EventTiming = {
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

export type EventTiming = (typeof EventTiming)[keyof typeof EventTiming];

export interface PostSourcePostFollowUpCaptureModel {
  readonly runId: string;
  readonly pipelineId: string;
  /** The run's kind; present on a section's last run. */
  readonly kind?: WorkKind;
  /** What queued the run; absent from a server that predates the field, which the console counts as manual. */
  readonly trigger?: RunTrigger;
  /** `finishedAt`, else `queuedAt` (UTC ISO-8601). */
  readonly at: string;
  readonly status: PostSourcePostFollowUpCaptureStatus;
  /** Why the run stopped, such as `pageLimit`. */
  readonly reason?: RunReason;
  /** Posts first seen in the run (`run.captured`). */
  readonly newPosts: number;
  /** Links the run found (`run.discovered`). */
  readonly found: number;
}

/** Mirrors one section of a source that a pipeline follows. */
export interface PostSourceSectionOverviewModel {
  readonly pipelineId: string;
  readonly name: string;
  readonly url?: string;
  /** The pipeline is not paused and has an enabled capture schedule. */
  readonly collecting: boolean;
  /** The configured stage that a manual source run should queue. */
  readonly postFollowUpCaptureKind?: WorkKind;
  /** The work kind of the earliest enabled schedule. */
  readonly nextWorkKind?: WorkKind;
  readonly paused: boolean;
  /** The enabled capture schedule's interval, ISO-8601 (`PT6H`); omitted when off. */
  readonly captureEvery?: string;
  /** The enabled check schedule's interval, ISO-8601 (`P1D`); omitted when off. */
  readonly checkEvery?: string;
  readonly maxPages?: number;
  readonly lastRun?: PostSourcePostFollowUpCaptureModel;
  readonly nextDueAt?: string;
  /** Posts whose first link capture came from this section's runs. */
  readonly posts: number;
  /** Active subscriptions on this section. */
  readonly subscribers: number;
}

/** Mirrors the newest refusal or challenge a source's host answered. */
export interface PostSourceRefusalModel {
  readonly at: string;
  readonly outcome: FetchOutcome;
  readonly message?: string;
}

/** Mirrors how politely a source is read and whether its host is held back. */
export interface PostSourceHealthModel {
  readonly hostKey: string;
  /** The gap between two page reads, in milliseconds. */
  readonly minDelayMs: number;
  readonly pausedUntil?: string;
  readonly pauseReason?: FetchOutcome;
  readonly consecutiveFailures: number;
  readonly lastRefusal?: PostSourceRefusalModel;
}

/** Mirrors `PostSourceOverviewModel`: one registered source as the console's Sources area shows it. */
export interface PostSourceOverviewModel {
  readonly postSourceId: string;
  /** The display name, falling back to the handle. */
  readonly name: string;
  readonly family: PostSourceFamily;
  readonly handle: string;
  /** Same-origin address of the source icon when a copy has been stored. */
  readonly faviconUrl?: string;
  /** Omitted when the source belongs to no publisher. */
  readonly postPublisherId?: string;
  /** The catalog entry that set the source up; omitted or null for a source registered by hand. */
  readonly catalogKey?: string | null;
  readonly state: PostSourceOverviewState;
  /** Source master gate and access; optional when connected to an older host. */
  readonly postSourceState?: PostSourceState;
  readonly permission?: PostSourcePermission;
  /** The newest capture run across the source's sections; omitted when none ran. */
  readonly lastPostFollowUpCapture?: PostSourcePostFollowUpCaptureModel;
  /** The newest of those runs that succeeded, completed or partial; omitted before the first one or by an older host. */
  readonly lastSuccessfulPostFollowUpCapture?: PostSourcePostFollowUpCaptureModel;
  /** The earliest next capture among enabled schedules of unpaused sections. */
  readonly nextPostFollowUpCaptureAt?: string;
  readonly postCount?: number;
  /** The source's posts that carry a tags answer of any status: the total of its unfiltered processed list. Omitted by an older host. */
  readonly processedCount?: number;
  /** New posts per UTC day over 14 days, oldest first; the last entry is today. */
  readonly newPostsDaily: readonly number[];
  readonly sections: readonly PostSourceSectionOverviewModel[];
  readonly health: PostSourceHealthModel;
}

/** The longest publisher key, as `PostPublisherConstants.MaxKeyLength` of the be contract (characters). */
export const PostPublisherKeyMaxLength = 64;

/** A publisher key: lowercase snake_case, as the service checks a declared one. */
export const PostPublisherKeyPattern = /^[a-z0-9]+(?:_[a-z0-9]+)*$/;

/** Mirrors `PostPublisherModel`: a publisher whose channels or branches are its sources. */
export interface PostPublisherModel {
  readonly id: string;
  /** Lowercase snake_case, unique among publishers; selectors match a publisher by it. */
  readonly key: string;
  readonly name: string;
  /** What the publisher is; the service always sends it, `null` when nothing is said. */
  readonly description: string | null;
  /** Whether the publisher was declared. */
  readonly isDeclared: boolean;
  /** When the publisher was declared. */
  readonly createdAt: string;
  /** When the publisher was last saved. */
  readonly updatedAt: string;
}

/** Declares a post publisher; a taken key or name returns that publisher unchanged, the key's holder first. */
export interface PostPublisherDraft {
  /** Matches `PostPublisherKeyPattern` within `PostPublisherKeyMaxLength`; a missing or blank one is refused. */
  readonly key: string;
  readonly name: string;
  readonly description?: string;
}

/** Updates an operator-managed source. Omitted fields keep their saved values. */
export interface PostSourceUpdate {
  readonly name?: string;
  /** Moves the source under another publisher; every source keeps one. */
  readonly postPublisherId?: string;
  /** Pauses the source without changing individual pipeline choices. */
  readonly paused?: boolean;
  /** The older switch: `true` sets `auto`, `false` sets `off`. */
  readonly aiAllowed?: boolean;
  /** How a model may process the source's posts; wins over `aiAllowed`, which must agree when both are sent. */
  readonly modelProcessing?: ModelProcessingMode;
}

/** Sets the gap between two page reads of a source's host, 1000 to 60000 ms. */
export interface PostSourceReadingUpdate {
  readonly minDelayMs: number;
}

/** Mirrors `PostSourcePostModel`: one post of a source, newest first in its list. */
export interface PostSourcePostModel {
  readonly postId: string;
  readonly title?: string;
  /** The `PostKind`, such as `event` or `article`. */
  readonly kind: PostKind;
  readonly state: PostState;
  readonly revision: number;
  readonly firstSeenAt: string;
  readonly lastChangedAt: string;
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
  readonly imageUrls?: readonly string[];
  /** Unresolved photo and phone capture issues on a post detail lookup. */
  readonly captureFlags?: readonly string[];
  /** Housing facts when SCFD recognizes the listing's source fields. */
  readonly listing?: PostSourceListingSummary;
  readonly publisherCategory?: string;
  readonly eventTiming?: EventTiming;
  readonly venue?: string;
  readonly city?: string;
}

/** Mirrors `PostRevisionModel`: one revision of a post and the top-level fields that changed. */
export interface PostRevisionModel {
  readonly revision: number;
  readonly at: string;
  /** `created` for the first revision; otherwise the changed `base` field names, such as `location`. */
  readonly changed: readonly string[];
}
