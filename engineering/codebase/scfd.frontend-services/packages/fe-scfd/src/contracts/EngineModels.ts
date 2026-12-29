import type { WorkType } from './RegistrationEnums';
import type { SubjectType } from './SubjectModels';
import {
  DatePrecisionLevel,
  type FetchOutcomeType,
  type ChallengeType,
  type HostPauseScopeType,
  type LinkSignalType,
  type LinkCheckRunKind,
  type PostDuplicateMatchType,
  type RunReasonType,
  type SubscriptionType,
} from './WireVocabularies';
import type {
  BackfillModeType,
  ContactType,
  DateRoleType,
  DeliveryEventType,
  ExtractionTierLevel,
  LinkRoleType,
  LinkStatus,
  MediaType,
  LocationType,
  PostType,
  PostLinkType,
  PostTimeframeType,
  PriceRoleType,
  SelectorVerdictType,
  DeliveryModeType,
  SubscriptionStatus,
} from './WireVocabularies';

/** Defines the state of a run in the engine. */
export const RunStatus = {
  /** Refers to the queued status. */
  Queued: 'queued',
  /** Refers to the running status. */
  Running: 'running',
  /** Refers to the completed status. */
  Completed: 'completed',
  /** Refers to the partial status. */
  Partial: 'partial',
  /** Refers to the failed status. */
  Failed: 'failed',
  /** Refers to the cancelled status. */
  Cancelled: 'cancelled',
  /** Refers to the interrupted status. */
  Interrupted: 'interrupted',
  /** Refers to the paused status. */
  Paused: 'paused',
} as const;

export type RunStatus = (typeof RunStatus)[keyof typeof RunStatus];

/** Defines whether a canonical post is still on its source. */
export const PostStatus = {
  /** Refers to the live state. */
  Live: 'live',
  /** Refers to the suspect state. */
  Suspect: 'suspect',
  /** Refers to the gone state. */
  Gone: 'gone',
} as const;

export type PostStatus = (typeof PostStatus)[keyof typeof PostStatus];

/** Defines what queued a run — a person (`manual`, the console's "run now") or a schedule row. */
export const RunTriggerType = {
  /** Refers to the manual trigger. */
  Manual: 'manual',
  /** Refers to the schedule trigger. */
  Schedule: 'schedule',
  /** Refers to the continuation trigger. */
  Continuation: 'continuation',
  /** Refers to the join trigger. */
  Join: 'join',
  /** Refers to the intake trigger. */
  Intake: 'intake',
  /** Refers to the link trigger. */
  Link: 'link',
} as const;

export type RunTriggerType = (typeof RunTriggerType)[keyof typeof RunTriggerType];

/** Defines what became of one listing a run was asked to collect. */
export const RunSectionStatus = {
  /** Refers to a listing the run is still working on. */
  Pending: 'pending',
  /** Refers to a listing read whole. */
  Read: 'read',
  /** Refers to a listing the run left unfinished. */
  Stopped: 'stopped',
  /** Refers to a listing of which nothing was read, refused by the host or a rule. */
  Refused: 'refused',
  /** Refers to a listing none of whose work was started. */
  NotReached: 'notReached',
} as const;

export type RunSectionStatus = (typeof RunSectionStatus)[keyof typeof RunSectionStatus];

/** Mirrors one listing a run was asked to collect, and what became of it. */
export interface RunSectionModel {
  /** The listing's address as it was asked for. */
  readonly url: string;
  /** The category row the listing belongs to, absent for a section that is no category. */
  readonly categoryId?: string;
  readonly status: RunSectionStatus;
  /** Why the run ended short of the listing, absent when it was read or is pending. */
  readonly stopReasonType?: RunReasonType;
  /** What a fetch under the listing met, absent when it was read or is pending, or no fetch failed. */
  readonly fetchOutcomeType?: FetchOutcomeType;
}

/** Mirrors a durable execution and its progress counters. */
export interface RunModel {
  readonly id: string;
  readonly pipelineId: string;
  readonly type: WorkType;
  /** What queued the run. */
  readonly triggerType: RunTriggerType;
  readonly status: RunStatus;
  readonly queuedAtUtc: string;
  readonly startedAtUtc?: string;
  readonly finishedAtUtc?: string;
  readonly captured: number;
  readonly newPosts?: number;
  readonly unchanged: number;
  readonly discovered: number;
  readonly failed: number;
  readonly pages: number;
  readonly requests: number;
  readonly bytes: number;
  readonly fetchOutcomeType?: FetchOutcomeType;
  readonly completionReasonType?: RunReasonType;
  readonly message?: string;
  /** Mirrors `RunModel.IsAttentionNeeded` (`RunAttention.IsMatch`). */
  readonly isAttentionNeeded: boolean;
  /** The listings the run was asked to collect, on a read of one run only and absent when none was recorded. */
  readonly sections?: readonly RunSectionModel[];
}

/** Mirrors the queue and refusal state of one source host lane. */
export interface HostHealthModel {
  readonly hostKey: string;
  readonly lane: string;
  /** When the lane's work may be claimed again; absent when no pause holds it. */
  readonly pausedUntilUtc?: string;
  /** Whose pause lasts longest, the whole host's or the lane's. */
  readonly pauseScopeType?: HostPauseScopeType;
  readonly pauseReasonType?: FetchOutcomeType;
  readonly pauseChallengeType?: ChallengeType;
  readonly consecutiveFailures: number;
  readonly lastChallengeType?: ChallengeType;
  readonly queued: number;
  readonly running: number;
}

/** A confirmed content match to another source URL. */
export interface PostDuplicateModel {
  readonly groupId: string;
  readonly referencePostId: string;
  readonly referenceUrl: string;
  readonly matchType: PostDuplicateMatchType;
  readonly similarity: number;
  /** The reference link's source, when the read knows it; a tenant's copy drops a source it may not see. */
  readonly referenceContentSourceId?: string;
}

/** Mirrors one source view of a canonical post. */
export interface PostLinkModel {
  readonly id: string;
  readonly contentSourceId: string;
  readonly externalKey: string;
  readonly url: string;
  readonly status: LinkStatus;
  readonly roleType: LinkRoleType;
  readonly captureId?: string;
  readonly capturedAtUtc?: string;
  readonly lastCheckedAtUtc?: string;
  readonly lastSeenAtUtc?: string;
  readonly nextCheckEligibleAtUtc?: string;
  readonly lastCheckOutcomeType?: LinkSignalType;
  readonly lastCheckHttpStatus?: number;
  readonly lastCheckRunId?: string;
  readonly lastCheckRunType?: LinkCheckRunKind;
  readonly checkCount?: number;
  readonly sourceFields?: Readonly<Record<string, unknown>>;
  readonly duplicate?: PostDuplicateModel;
}

/** Mirrors a canonical post, its source links and field provenance. */
export interface PostModel {
  readonly id: string;
  readonly status: PostStatus;
  readonly revision: number;
  readonly base: {
    readonly schema: string;
    readonly type?: PostType;
    readonly title?: string;
    readonly text?: string;
    readonly author?: { readonly name?: string; readonly handle?: string; readonly url?: string };
    /** Published strings are displayed directly; this view performs no decimal arithmetic. */
    readonly prices?: readonly {
      readonly raw?: string;
      readonly currency?: string;
      readonly roleType: PriceRoleType;
      readonly free: boolean;
    }[];
    readonly postedAt?: {
      readonly value: string;
      readonly precisionLevel: DatePrecisionLevel;
      readonly timeZone?: string;
    };
    readonly dates?: readonly {
      readonly roleType: DateRoleType;
      readonly value: string;
      readonly end?: string;
      readonly precisionLevel: DatePrecisionLevel;
      readonly raw?: string;
    }[];
    readonly location?: {
      readonly mentions: readonly { readonly text: string; readonly type: LocationType }[];
      readonly geo?: { readonly latitude: number; readonly longitude: number };
    };
    readonly contacts?: readonly { readonly type: ContactType; readonly value: string; readonly raw?: string }[];
    readonly media?: readonly { readonly type: MediaType; readonly url: string; readonly role?: string }[];
    readonly links?: readonly { readonly type: PostLinkType; readonly url: string; readonly text?: string }[];
    readonly sourceTags?: readonly string[];
    readonly tags?: readonly {
      readonly tag: string;
      readonly tierLevel: ExtractionTierLevel;
      readonly version?: string;
    }[];
    readonly flags?: readonly string[];
    readonly extraction?: {
      readonly normVersion: string;
      readonly rulesVersion: string;
      readonly ai?: unknown;
    };
    readonly language?: {
      readonly code: string;
      readonly script?: string;
      readonly isMixed: boolean;
      readonly confidence?: number;
    };
    readonly extras?: Readonly<Record<string, unknown>>;
  };
  readonly links: readonly PostLinkModel[];
  readonly fieldSources: Readonly<Record<string, string>>;
  readonly firstSeenAtUtc: string;
  readonly lastUpdatedAtUtc: string;
  readonly mergedInto?: string;
}

/** Mirrors `SubscriptionSelector`: the posts a selector subscription takes. */
export interface SubscriptionSelector {
  readonly subjectTypes: readonly SubjectType[];
  readonly domains: readonly { readonly key: string; readonly except: readonly string[] }[];
  readonly topics: readonly string[];
  readonly excludeDomains: readonly string[];
  readonly excludeTopics: readonly string[];
  readonly excludeTimeframes: readonly PostTimeframeType[];
  readonly contentSources: {
    readonly include: readonly SelectorContentSourceRef[];
    readonly exclude: readonly SelectorContentSourceRef[];
  };
}

/** Mirrors `SelectorContentSourceRef`: a publisher, content source or pipeline a selector names. */
export interface SelectorContentSourceRef {
  readonly contentPublisherId?: string;
  readonly contentSourceId?: string;
  readonly pipelineId?: string;
  readonly context: Readonly<Record<string, string>>;
}

/** Mirrors `SubscriptionMatch`: why a selector's event was delivered. */
export interface SubscriptionMatch {
  readonly selectorVersion: number;
  readonly verdictType: SelectorVerdictType;
  readonly clauses: readonly string[];
}

/** Mirrors `SubscriptionModel`: what a tenant follows, and how its posts reach it. */
export interface SubscriptionModel {
  readonly id: string;
  readonly tenantId: string;
  readonly type: SubscriptionType;
  /** The pipeline a channel subscription follows; absent for the other kinds. */
  readonly pipelineId?: string;
  /** A selector subscription's name; absent for the other kinds. */
  readonly name?: string;
  /** A selector subscription's posts; absent for the other kinds. */
  readonly selector?: SubscriptionSelector;
  readonly selectorVersion?: number;
  /** The tags or keyword sets a tag or keyword subscription matches; empty for the other kinds. */
  readonly rules: readonly string[];
  readonly schema?: string;
  /** Narrows a channel subscription to some of its posts, such as `tag:music`. */
  readonly filterKey?: string;
  /** The longest its posts may go unchecked, as a .NET time span such as `06:00:00`. */
  readonly maxStaleness?: string;
  readonly modeType: DeliveryModeType;
  readonly backfillModeType: BackfillModeType;
  readonly status: SubscriptionStatus;
  readonly context: Readonly<Record<string, string>>;
  readonly createdAtUtc: string;
  /** When the tenant last pulled the log, to the minute; absent when it never did. */
  readonly lastReadAtUtc?: string;
  /** The events the next pull would start with, counted to 1000; absent from the answer of a write. */
  readonly pending?: number;
  /** Whether more events wait than `pending` counts. */
  readonly hasMorePending?: boolean;
  /** When the first waiting event occurred; absent when none waits. */
  readonly oldestPendingAtUtc?: string;
}

/** Mirrors a pull delivery event and its immutable payload snapshot. */
export interface DeliveryEvent {
  readonly eventId: string;
  /** The content identity, equal across subscriptions. */
  readonly itemId: string;
  readonly subscriptionId: string;
  /** The pipeline the subscription follows; absent for tag and keyword subscriptions. */
  readonly pipelineId?: string;
  readonly type: DeliveryEventType;
  readonly postId?: string;
  readonly revision?: number;
  readonly occurredAtUtc: string;
  readonly linkId?: string;
  readonly runId?: string;
  readonly reason?: string;
  /** The subscription's context. */
  readonly context?: Readonly<Record<string, string>>;
  readonly match?: SubscriptionMatch;
  readonly data?: unknown;
}

/** One page of a cursor read: its items, the opaque cursor after the last one and whether more wait. */
export interface CursorPage<T> {
  readonly data: readonly T[];
  readonly next: string;
  readonly hasMore: boolean;
}
