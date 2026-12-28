import type { SubjectRoleType } from './SubjectModels';
import type { PostStatus } from './EngineModels';
import type { ListingSpaceSummary } from './ListingModels';
import type { ContentSourceFilteredPage, ContentSourcePostQuery } from './ContentSourcePostQuery';
import type { PostType } from './WireVocabularies';
import {
  type AiFailureReasonType,
  type AiErrorKind,
  type AiOutcome,
  DateCertaintyType,
  DatePrecisionLevel,
  type ExtractionStatus,
  ExtractionUseCaseType,
  type PostTimeframeType,
  type ProcessingPassType,
} from './WireVocabularies';

/** Defines the subject types a `post-tags` answer names. */
export const PostSubjectType = {
  /** Refers to the event type. */
  Event: 'event',
  /** Refers to the listing type. */
  Listing: 'listing',
  /** Refers to the none type. */
  None: 'none',
  /** Refers to the unsure type. */
  Unsure: 'unsure',
} as const;

export type PostSubjectType = (typeof PostSubjectType)[keyof typeof PostSubjectType];

/** Mirrors `ProcessedAnswerModel`: who answered, with which prompt, at what cost, how fast and with how many tokens. */
export interface ProcessedAnswerModel {
  /** The stored rule key when code produced this answer. */
  readonly rule?: string;
  /** `anthropic`, `openai` or another provider; absent when no model answered. */
  readonly provider?: string;
  /** The model id, such as `claude-haiku-5-5`. */
  readonly model?: string;
  readonly promptVersion?: number;
  /** The attempt's cost in micro-USD, from the inference log; absent when the log holds no row. */
  readonly costMicroUsd?: number;
  /** The attempt's wall-clock time in milliseconds, from the inference log. */
  readonly latencyMs?: number;
  /** The attempt's input tokens, cached ones included, from the inference log. */
  readonly inputTokens?: number;
  /** The attempt's output tokens, reasoning included, from the inference log. */
  readonly outputTokens?: number;
  readonly answeredAt: string;
}

/** Mirrors `ProcessedDomainModel`: one taxonomy node of a tags answer. */
export interface ProcessedDomainModel {
  /** The node's key, such as `style-fashion/womens-fashion`. */
  readonly key: string;
  /** The node's English label. */
  readonly label: string;
  readonly isPrimary: boolean;
}

/** Mirrors `ProcessedFlagModel`: a field the model or the checks were unsure of. */
export interface ProcessedFlagModel {
  readonly field: string;
  readonly reason: string;
  readonly proposed?: string;
}

/** Mirrors `ProcessedTagsModel`: a post's `post-tags` answer. */
export interface ProcessedTagsModel {
  /** `done`, `failed` or `unavailable`. */
  readonly status: ExtractionStatus;
  readonly errorType?: AiFailureReasonType;
  /** Whether SCFD gave the pass up after repeated failures; a new text, re-run or backfill queues it again. */
  readonly isParked: boolean;
  /** The tries counted against the pass's queued work; 0 when nothing waits or nothing failed. */
  readonly failureCount: number;
  /** Whether the answer is about the post's current title and text. */
  readonly isCurrent: boolean;
  readonly subjectType?: PostSubjectType;
  /** The nodes the answer kept, the primary one first. */
  readonly domains: readonly ProcessedDomainModel[];
  readonly topics: readonly string[];
  readonly about?: string;
  /** `upcoming`, `ongoing`, `past`, `evergreen` or `unsure`. */
  readonly timeframeType?: PostTimeframeType;
  readonly titleEn?: string;
  readonly confidence?: number;
  readonly flags: readonly ProcessedFlagModel[];
  readonly answer: ProcessedAnswerModel;
}

/** Mirrors `ProcessedOccurrenceModel`: one run of an event as an extraction answer states it. */
export interface ProcessedOccurrenceModel {
  readonly starts?: string;
  readonly ends?: string;
  /** `year`, `month`, `day`, `hour` or `minute`. */
  readonly precisionLevel?: DatePrecisionLevel;
  /** `stated` or `estimated`. */
  readonly certaintyType?: DateCertaintyType;
}

/** Mirrors `ProcessedPriceModel`: a stated price; `label` is the period of a rent. */
export interface ProcessedPriceModel {
  readonly amount?: number;
  readonly currency?: string;
  readonly label?: string;
  readonly basisType?: string;
}

/** Mirrors `ProcessedEventSummary`: the parts of an `extract-event` answer a card shows. */
export interface ProcessedEventSummary {
  readonly name?: string;
  readonly originalName?: string;
  readonly editionLabel?: string;
  readonly occurrences: readonly ProcessedOccurrenceModel[];
  readonly venue?: string;
  readonly city?: string;
  readonly country?: string;
  readonly formatType?: string;
  /** `free`, `ticketed`, `application` or `unknown`. */
  readonly accessType?: string;
  readonly prices: readonly ProcessedPriceModel[];
  readonly status?: string;
  /** Language tags stated for the event itself. */
  readonly languages?: readonly string[];
}

/** Mirrors `ProcessedListingSummary`: the parts of an `extract-listing` answer a card shows. */
export interface ProcessedListingSummary {
  /** `sale`, `rent`, `service` or `unsure`. */
  readonly offerType?: string;
  readonly propertyType?: string;
  readonly space?: ListingSpaceSummary;
  readonly price?: ProcessedPriceModel;
  readonly rooms?: number;
  readonly areaM2?: number;
  readonly floor?: number;
  readonly buildingFloors?: number;
  readonly district?: string;
  readonly city?: string;
}

/** Mirrors `ProcessedExtractionModel`: a post's extraction answer about the same content as its tags. */
export interface ProcessedExtractionModel {
  /** `extract-event` or `extract-listing`. */
  readonly useCaseType: ExtractionUseCaseType;
  readonly status: ExtractionStatus;
  readonly errorType?: AiFailureReasonType;
  /** Whether SCFD gave the pass up after repeated failures; a new text, re-run or backfill queues it again. */
  readonly isParked: boolean;
  /** The tries counted against the pass's queued work; 0 when nothing waits or nothing failed. */
  readonly failureCount: number;
  /** `announcement`, `update`, `report`, `mention` or `unsure`. */
  readonly roleType?: SubjectRoleType;
  readonly event?: ProcessedEventSummary;
  readonly listing?: ProcessedListingSummary;
  readonly flags: readonly ProcessedFlagModel[];
  readonly answer: ProcessedAnswerModel;
}

/** Mirrors `ContentSourceProcessedPostModel`: one post with what the AI passes made of it. */
export interface ContentSourceProcessedPostModel {
  readonly postId: string;
  readonly title: string;
  readonly url?: string;
  readonly revision: number;
  readonly firstSeenAt: string;
  /** The post's `PostType`, such as `event` or `news`. */
  readonly type: PostType;
  /** The post's rolled-up existence state, such as `live`. */
  readonly status: PostStatus;
  /** When the post went gone at its source; omitted while it is live. */
  readonly goneAt?: string;
  /** When the post itself was published at its source; omitted when its reader cannot tell. */
  readonly postedAt?: string;
  /** The language of the post's text, or the locale of its page when the text tells none. */
  readonly language?: string;
  /** The section whose run first captured the post from this source; omitted when no run did. */
  readonly pipelineId?: string;
  /** The post's first image, using the private stored copy when available; omitted when it has none. */
  readonly imageUrl?: string;
  readonly tags: ProcessedTagsModel;
  readonly extraction?: ProcessedExtractionModel;
}

/** Mirrors `ProcessedEvidenceModel`: the verbatim quotes an extraction answer keeps behind one field. */
export interface ProcessedEvidenceModel {
  /** The field's JSON path, as the flags name it: `occurrences[0]`, `registration.opens` or `rentalTerms.deposit`. */
  readonly field: string;
  /** The value in short words, for a field the extraction summary does not carry; absent for a date or a price. */
  readonly value?: string;
  /** `stated` or `estimated` for an occurrence, `present`, `absent` or `conflict` for a rental term. */
  readonly certaintyType?: string;
  /** The quotes copied from the post, one per claim. */
  readonly quotes: readonly string[];
}

/** Mirrors `ProcessedPassModel`: one AI pass over a post, with the inference it ran as. */
export interface ProcessedPassModel {
  /** `post-tags`, `extract-event` or `extract-listing`. */
  readonly passType: ProcessingPassType;
  /** `done`, `failed` or `unavailable`. */
  readonly status: ExtractionStatus;
  readonly errorType?: AiFailureReasonType;
  /** Whether SCFD gave the pass up after repeated failures; a new text, re-run or backfill queues it again. */
  readonly isParked: boolean;
  /** The tries counted against the pass's queued work; 0 when nothing waits or nothing failed. */
  readonly failureCount: number;
  /** The AI module's inference id the answer ran as — its run in the inference log. */
  readonly inferenceId?: string;
  readonly answer: ProcessedAnswerModel;
  /** Every call the inference log holds for this pass over the revision, oldest first; empty for a rule's answer. */
  readonly attempts: readonly ProcessedAttemptModel[];
}

/** Mirrors `ProcessedAttemptModel`: one model call of a pass, from the inference log. */
export interface ProcessedAttemptModel {
  /** The inference id, the call's row in the inference log. */
  readonly id: string;
  /** When the call started. */
  readonly atUtc: string;
  readonly provider: string;
  readonly model: string;
  readonly promptVersion: number;
  /** The call's number within its run, from 1, when the AI module retried it. */
  readonly attempt: number;
  /** How the call ended. */
  readonly outcome: AiOutcome;
  /** The error's kind for a call that did not succeed. */
  readonly errorKind?: AiErrorKind;
  readonly error?: string;
  readonly costMicroUsd: number;
  /** Whether the route had a price, so `costMicroUsd` is a real cost rather than zero. */
  readonly isPriced: boolean;
  readonly latencyMs: number;
  readonly inputTokens: number;
  readonly outputTokens: number;
}

/** Mirrors `ContentSourceProcessedPostDetailsModel`: one processed post opened in full. */
export interface ContentSourceProcessedPostDetailsModel {
  /** The post exactly as the processed list reads it: every tag, the unsure flags. */
  readonly post: ContentSourceProcessedPostModel;
  /** The quotes behind the extraction's fields; empty without an extraction. */
  readonly evidence: readonly ProcessedEvidenceModel[];
  /** Each AI pass the post carries, the tags pass first. */
  readonly passes: readonly ProcessedPassModel[];
}

/** Mirrors `ContentSourceProcessedQuery`: the posts query's shape, without its one-post narrowing. */
export type ContentSourceProcessedQuery = Omit<ContentSourcePostQuery, 'postId'>;

/** Mirrors `ContentSourceProcessedPage`: `matched` counts the search and filters, `total` every processed post. */
export type ContentSourceProcessedPage = ContentSourceFilteredPage<ContentSourceProcessedPostModel>;

/** Mirrors the processed route's page sizes. */
export const ContentSourceProcessedLimits = { default: 30, max: 90 } as const;
