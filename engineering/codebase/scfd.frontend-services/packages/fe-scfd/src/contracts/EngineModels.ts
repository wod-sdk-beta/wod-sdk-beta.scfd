import type { WorkKind } from './RegistrationEnums';

/** Mirrors `RunTrigger`: what queued a run — a person (`manual`, the console's "run now") or a schedule row. */
export type RunTrigger = 'manual' | 'schedule' | 'continuation' | 'join' | 'intake' | 'link';

/** Mirrors a durable execution and its progress counters. */
export interface RunModel {
  readonly id: string;
  readonly containerId: string;
  readonly pipelineId: string;
  readonly kind: WorkKind;
  /** What queued the run; a server that predates the field leaves it out, and the console then counts the run as manual. */
  readonly trigger?: RunTrigger;
  readonly status: 'queued' | 'running' | 'completed' | 'partial' | 'failed' | 'cancelled' | 'interrupted' | 'paused';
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
  readonly fetchOutcome?: string;
  readonly completionReason?: string;
  readonly message?: string;
  /**
   * Mirrors `RunModel.NeedsAttention` (`RunAttention.Matches`): failed, interrupted, or partial for a reason other than
   * `page_limit` / `item_limit`. A server that predates the field leaves it out.
   */
  readonly needsAttention?: boolean;
}

/** Mirrors the queue and refusal state of one source host lane. */
export interface HostHealthModel {
  readonly hostKey: string;
  readonly lane: string;
  readonly pausedUntilUtc?: string;
  readonly consecutiveFailures: number;
  readonly lastChallengeKind?: string;
  readonly queued: number;
  readonly running: number;
}

/** A confirmed content match to another source URL. */
export interface PostDuplicateModel {
  readonly groupId: string;
  readonly referencePostId: string;
  readonly referenceUrl: string;
  readonly match: 'exact' | 'similar';
  readonly similarity: number;
  /** The source of the reference link, when the read knows it; a tenant's copy drops a reference to a source it may not see. */
  readonly referenceSourceId?: string;
}

/** Mirrors one source view of a canonical post. */
export interface PostLinkModel {
  readonly id: string;
  readonly sourceId: string;
  readonly externalKey: string;
  readonly url: string;
  readonly state: string;
  readonly role: string;
  readonly captureId?: string;
  readonly capturedAtUtc?: string;
  readonly lastCheckedAtUtc?: string;
  readonly lastSeenAtUtc?: string;
  readonly nextCheckEligibleAtUtc?: string;
  readonly lastCheckOutcome?: string;
  readonly lastCheckHttpStatus?: number;
  readonly lastCheckRunId?: string;
  readonly lastCheckRunKind?: string;
  readonly checkCount?: number;
  readonly sourceFields?: Readonly<Record<string, unknown>>;
  readonly duplicate?: PostDuplicateModel;
}

/** Mirrors a canonical post, its source links and field provenance. */
export interface PostModel {
  readonly id: string;
  readonly containerId: string;
  readonly state: 'live' | 'suspect' | 'gone';
  readonly revision: number;
  readonly base: {
    readonly schema: string;
    readonly kind?: string;
    readonly title?: string;
    readonly text?: string;
    readonly author?: { readonly name?: string; readonly url?: string; readonly id?: string };
    /** Published strings are displayed directly; this view performs no decimal arithmetic. */
    readonly prices?: readonly {
      readonly raw?: string;
      readonly currency?: string;
      readonly role: string;
      readonly free: boolean;
    }[];
    readonly postedAt?: { readonly value: string; readonly precision: string; readonly timeZone?: string };
    readonly dates?: readonly {
      readonly role: string;
      readonly value: string;
      readonly end?: string;
      readonly precision: string;
      readonly raw?: string;
    }[];
    readonly location?: {
      readonly mentions: readonly { readonly text: string; readonly kind: string }[];
      readonly geo?: { readonly latitude: number; readonly longitude: number };
    };
    readonly contacts?: readonly { readonly kind: string; readonly value: string; readonly raw?: string }[];
    readonly media?: readonly { readonly kind: string; readonly url: string; readonly role?: string }[];
    readonly links?: readonly { readonly kind: string; readonly url: string; readonly text?: string }[];
    readonly sourceTags?: readonly string[];
    readonly tags?: readonly { readonly tag: string; readonly tier: string; readonly version?: string }[];
    readonly flags?: readonly string[];
    readonly extraction?: {
      readonly normVersion: string;
      readonly rulesVersion: string;
      readonly ai?: unknown;
    };
    readonly language?: {
      readonly code: string;
      readonly script?: string;
      readonly mixed: boolean;
      readonly confidence?: number;
    };
    readonly extras?: Readonly<Record<string, unknown>>;
  };
  readonly links: readonly PostLinkModel[];
  readonly fieldSources: Readonly<Record<string, string>>;
  readonly firstSeenAtUtc: string;
  readonly lastChangedAtUtc: string;
  readonly mergedInto?: string;
}

/** Mirrors a tenant's pipeline subscription. */
export interface SubscriptionModel {
  readonly id: string;
  readonly tenantId: string;
  readonly pipelineId?: string;
  readonly schema?: string;
  readonly filterKey?: string;
  readonly mode: string;
  readonly state: string;
  readonly context: Readonly<Record<string, string>>;
  readonly createdAtUtc: string;
}

/** Mirrors a pull delivery event and its immutable payload snapshot. */
export interface DeliveryEvent {
  readonly eventId: string;
  readonly subscriptionId: string;
  /** The pipeline the subscription follows; absent for tag and keyword subscriptions. */
  readonly pipelineId?: string;
  readonly type: string;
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
