import type { WorkType } from './RegistrationEnums';
import {
  DatePrecisionLevel,
  type FetchOutcomeType,
  type HostChallengeKind,
  type LinkCheckOutcome,
  type LinkCheckRunKind,
  type PostDuplicateMatchType,
  type RunReasonType,
} from './WireVocabularies';
import type {
  ContactType,
  DateRoleType,
  DeliveryEventType,
  ExtractionTierLevel,
  LinkRoleType,
  LinkStatus,
  MediaType,
  MentionKind,
  PostType,
  PostLinkType,
  PriceRoleType,
  SubscriptionMode,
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

/** Mirrors a durable execution and its progress counters. */
export interface RunModel {
  readonly id: string;
  readonly pipelineId: string;
  readonly type: WorkType;
  /** What queued the run; a server that predates the field leaves it out, and the console then counts the run as manual. */
  readonly triggerType?: RunTriggerType;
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
  /**
   * Mirrors `RunModel.NeedsAttention` (`RunAttention.Matches`): failed, interrupted, or partial for a reason other than
   * `pageLimit` / `itemLimit`. A server that predates the field leaves it out.
   */
  readonly isAttentionNeeded?: boolean;
}

/** Mirrors the queue and refusal state of one source host lane. */
export interface HostHealthModel {
  readonly hostKey: string;
  readonly lane: string;
  readonly pausedUntilUtc?: string;
  readonly consecutiveFailures: number;
  readonly lastChallengeType?: HostChallengeKind;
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
  /** The source of the reference link, when the read knows it; a tenant's copy drops a reference to a source it may not see. */
  readonly referencePostSourceId?: string;
}

/** Mirrors one source view of a canonical post. */
export interface PostLinkModel {
  readonly id: string;
  readonly postSourceId: string;
  readonly externalKey: string;
  readonly url: string;
  readonly status: LinkStatus;
  readonly roleType: LinkRoleType;
  readonly captureId?: string;
  readonly capturedAtUtc?: string;
  readonly lastCheckedAtUtc?: string;
  readonly lastSeenAtUtc?: string;
  readonly nextCheckEligibleAtUtc?: string;
  readonly lastCheckOutcomeType?: LinkCheckOutcome;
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
    readonly author?: { readonly name?: string; readonly url?: string; readonly id?: string };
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
      readonly mentions: readonly { readonly text: string; readonly type: MentionKind }[];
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

/** Mirrors a tenant's pipeline subscription. */
export interface SubscriptionModel {
  readonly id: string;
  readonly tenantId: string;
  readonly pipelineId?: string;
  readonly schema?: string;
  readonly filterKey?: string;
  readonly modeType: SubscriptionMode;
  readonly status: SubscriptionStatus;
  readonly context: Readonly<Record<string, string>>;
  readonly createdAtUtc: string;
}

/** Mirrors a pull delivery event and its immutable payload snapshot. */
export interface DeliveryEvent {
  readonly eventId: string;
  readonly subscriptionId: string;
  /** The pipeline the subscription follows; absent for tag and keyword subscriptions. */
  readonly pipelineId?: string;
  readonly type: DeliveryEventType;
  readonly postId?: string;
  readonly revision?: number;
  readonly occurredAtUtc: string;
  readonly data?: unknown;
}

/** Carries an opaque, resumable subscription cursor. */
export interface CursorPage<T> {
  readonly data: readonly T[];
  readonly next: string;
  readonly hasMore: boolean;
}
