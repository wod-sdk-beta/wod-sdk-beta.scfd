import type { SubjectEventType } from './WireVocabularies';
import { CadenceType, DateCertaintyType, DatePrecisionLevel } from './WireVocabularies';
import type {
  OccurrenceStatus,
  SubjectEventUpdateType,
  SubjectPostUpdateType,
  SubjectStatus,
} from './WireVocabularies';

/** Defines the subject types, mirroring `SubjectType`. */
export const SubjectType = {
  /** Refers to the event type. */
  Event: 'event',
  /** Refers to the listing type. */
  Listing: 'listing',
} as const;

export type SubjectType = (typeof SubjectType)[keyof typeof SubjectType];

/** Defines what a post does for its subject, mirroring `SubjectRoleType`. */
export const SubjectRoleType = {
  /** Refers to the announcement role. */
  Announcement: 'announcement',
  /** Refers to the update role. */
  Update: 'update',
  /** Refers to the report role. */
  Report: 'report',
  /** Refers to the mention role. */
  Mention: 'mention',
  /** Refers to the unsure role. */
  Unsure: 'unsure',
} as const;

export type SubjectRoleType = (typeof SubjectRoleType)[keyof typeof SubjectRoleType];

/** Mirrors `OccurrencePlaceModel`. */
export interface OccurrencePlaceModel {
  readonly venue?: string;
  readonly city?: string;
  readonly country?: string;
}

/** Mirrors `OccurrenceModel`: one run of an event. */
export interface OccurrenceModel {
  readonly id: string;
  /** The edition label a source gave, else the year it starts. */
  readonly label: string;
  /** The occurrence's start. At month or year precision it uses the first day of that period. */
  readonly starts: string;
  readonly ends?: string;
  /** `year`, `month`, `day` or finer. */
  readonly precisionLevel: DatePrecisionLevel;
  /** `stated` or `estimated`. */
  readonly certaintyType: DateCertaintyType;
  /** The cadence predicted it and no source has announced it yet. */
  readonly isPredicted?: boolean;
  /** `scheduled`, `cancelled`, `postponed`, `held` or `unknown`. */
  readonly status: OccurrenceStatus;
  readonly place?: OccurrencePlaceModel;
}

/** Mirrors `SubjectYearSummaryModel`. */
export interface SubjectYearSummaryModel {
  readonly year: number;
  readonly occurrences: number;
  readonly isPredicted?: boolean;
  readonly posts: number;
}

/** Mirrors `SubjectSummaryModel`: one subject a search finds. */
export interface SubjectSummaryModel {
  readonly id: string;
  readonly subjectType: SubjectType;
  readonly name: string;
  readonly aliases: readonly string[];
  readonly primaryDomain?: string;
  /** The label of `primaryDomain`, in the reader's language. */
  readonly primaryDomainLabel?: string;
  readonly status: SubjectStatus;
  /** `annual`, `semiannual`, `quarterly`, `monthly`, `irregular` or `unknown`. */
  readonly cadenceType: CadenceType;
  readonly score?: number;
  readonly years: readonly SubjectYearSummaryModel[];
  /** The predicted start of the next occurrence, when available. */
  readonly predicted?: string;
  readonly occurrences: number;
  readonly posts: number;
  readonly contentSources: number;
  readonly lastSeenAtUtc: string;
  /** When the last post was found gone from its source; omitted while one is live, or with none. */
  readonly goneAtUtc?: string;
}

/** Mirrors `SubjectTimelineYearModel`. */
export interface SubjectTimelineYearModel {
  readonly year: number;
  readonly occurrences: readonly OccurrenceModel[];
  readonly posts: number;
}

/** Mirrors `SubjectTimelineModel`: a subject with its occurrences by year. */
export interface SubjectTimelineModel {
  readonly id: string;
  /** The subject asked for when it was merged into this one. */
  readonly requestedId?: string;
  readonly subjectType: SubjectType;
  readonly name: string;
  readonly aliases: readonly string[];
  readonly primaryDomain?: string;
  /** The label of `primaryDomain`, in the reader's language. */
  readonly primaryDomainLabel?: string;
  readonly status: SubjectStatus;
  readonly cadenceType: CadenceType;
  readonly cadenceConfidence: number;
  readonly firstSeenAtUtc: string;
  readonly lastSeenAtUtc: string;
  readonly posts: number;
  readonly contentSources: number;
  /** When the last post was found gone from its source; omitted while one is live, or with none. */
  readonly goneAtUtc?: string;
  readonly years: readonly SubjectTimelineYearModel[];
}

/** Mirrors `SubjectPostModel`: one post bound to a subject; its title and link, never its text. */
export interface SubjectPostModel {
  readonly postId: string;
  readonly roleType: SubjectRoleType;
  readonly updates: readonly SubjectPostUpdateType[];
  readonly occurrenceId?: string;
  /** The occurrence's start year, else the year posted or first seen. */
  readonly year: number;
  readonly title?: string;
  readonly link?: string;
  readonly contentSourceId?: string;
  readonly contentSource?: string;
  readonly postedAt?: string;
  readonly firstSeenAtUtc: string;
  readonly boundAtUtc: string;
}

/** Mirrors `SubjectCalendarEntryModel`: one occurrence on a calendar with its event. */
export interface SubjectCalendarEntryModel {
  readonly subjectId: string;
  readonly subjectType: SubjectType;
  readonly name: string;
  readonly primaryDomain?: string;
  readonly cadenceType: CadenceType;
  readonly occurrence: OccurrenceModel;
  readonly posts: number;
}

/** Mirrors `SubjectEvent`: one change of the subject change feed. */
export interface SubjectEvent {
  readonly eventId: string;
  /** `subject.created`, `occurrence.added` and the other `SubjectEventType` values. */
  readonly type: SubjectEventType;
  readonly occurredAtUtc: string;
  readonly subjectId: string;
  readonly subjectType: SubjectType;
  readonly name: string;
  readonly primaryDomain?: string;
  readonly status: SubjectStatus;
  readonly cadenceType: CadenceType;
  readonly occurrenceId?: string;
  readonly occurrence?: OccurrenceModel;
  readonly previous?: OccurrenceModel;
  readonly updates: readonly SubjectEventUpdateType[];
  readonly relatedSubjectId?: string;
  readonly replacesOccurrenceId?: string;
  readonly postId?: string;
}

/** The filters and page of a subject search. */
export interface SubjectSearchQuery {
  /** The name to search for, best matches first; blank lists by filters only, newest first. */
  readonly q?: string;
  /** The year to keep: the subjects with an occurrence or a post in it. */
  readonly year?: number;
  readonly type?: SubjectType;
  /** The taxonomy key the primary domain equals or sits under. */
  readonly domain?: string;
  /** The requested number of subjects per page. */
  readonly limit?: number;
  /** The `next` of the page before; a search by name has one page and takes none. */
  readonly cursor?: string;
}

/** The filters and page of a subject's posts. */
export interface SubjectPostsQuery {
  readonly year?: number;
  readonly role?: SubjectRoleType;
  /** The requested number of posts per page. */
  readonly limit?: number;
  readonly cursor?: string;
}

/** Represents the window of a subject calendar. */
export interface SubjectCalendarQuery {
  /** The window's first day. */
  readonly from: string;
  /** The window's last day. */
  readonly to: string;
  readonly domain?: string;
  readonly type?: SubjectType;
}

/** The filters and page of the subject change feed. */
export interface SubjectEventsQuery {
  readonly cursor?: string;
  readonly limit?: number;
  readonly type?: SubjectType;
  readonly domain?: string;
}

/** Mirrors `SubjectRouteConstants`: the routes, under `api/subjects`, and their limits. */
export const SubjectRouteConstants = {
  subjects: 'api/subjects',
  posts: 'posts',
  calendar: 'calendar',
  events: 'events',
  defaultSearchLimit: 20,
  maxSearchLimit: 100,
  defaultPostsLimit: 50,
  maxPostsLimit: 200,
  defaultEventsLimit: 100,
  maxEventsLimit: 500,
  maxCalendarDays: 366,
} as const;
