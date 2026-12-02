/** Defines whether a tenant is active or suspended, as the be contract's camelCase wire label. */
export const TenantState = {
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the suspended state. */
  Suspended: 'suspended',
} as const;

export type TenantState = (typeof TenantState)[keyof typeof TenantState];
/** Defines the api key state. */
export const ApiKeyState = {
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the revoked state. */
  Revoked: 'revoked',
} as const;

export type ApiKeyState = (typeof ApiKeyState)[keyof typeof ApiKeyState];
/** Defines the container kind. */
export const ContainerKind = {
  /** Refers to the pool kind. */
  Pool: 'pool',
  /** Refers to the private kind. */
  Private: 'private',
} as const;

export type ContainerKind = (typeof ContainerKind)[keyof typeof ContainerKind];
/** Defines the container state. */
export const ContainerState = {
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the archived state. */
  Archived: 'archived',
} as const;

export type ContainerState = (typeof ContainerState)[keyof typeof ContainerState];
/** Defines the source family. */
export const SourceFamily = {
  /** Refers to the page family. */
  Page: 'page',
  /** Refers to the structured family. */
  Structured: 'structured',
  /** Refers to the site family. */
  Site: 'site',
  /** Refers to the render family. */
  Render: 'render',
  /** Refers to the api family. */
  Api: 'api',
  /** Refers to the feed family. */
  Feed: 'feed',
  /** Refers to the link family. */
  Link: 'link',
  /** Refers to the listing family. */
  Listing: 'listing',
  /** Refers to the telegram family. */
  Telegram: 'telegram',
  /** Refers to the whatsapp family. */
  Whatsapp: 'whatsapp',
  /** Refers to the instagram family. */
  Instagram: 'instagram',
  /** Refers to the facebook family. */
  Facebook: 'facebook',
  /** Refers to the youtube family. */
  Youtube: 'youtube',
  /** Refers to the threads family. */
  Threads: 'threads',
  /** Refers to the x family. */
  X: 'x',
  /** Refers to the intake family. */
  Intake: 'intake',
  /** Refers to the manual family. */
  Manual: 'manual',
} as const;

export type SourceFamily = (typeof SourceFamily)[keyof typeof SourceFamily];
/** Defines the source coverage. */
export const SourceCoverage = {
  /** Refers to the whole coverage. */
  Whole: 'whole',
  /** Refers to the filtered coverage. */
  Filtered: 'filtered',
  /** Refers to the single coverage. */
  Single: 'single',
} as const;

export type SourceCoverage = (typeof SourceCoverage)[keyof typeof SourceCoverage];
/** Defines the source completeness. */
export const SourceCompleteness = {
  /** Refers to the complete completeness. */
  Complete: 'complete',
  /** Refers to the window completeness. */
  Window: 'window',
  /** Refers to the none completeness. */
  None: 'none',
} as const;

export type SourceCompleteness = (typeof SourceCompleteness)[keyof typeof SourceCompleteness];
/** Defines the source posture. */
export const SourcePosture = {
  /** Refers to the official posture. */
  Official: 'official',
  /** Refers to the licensed provider posture. */
  LicensedProvider: 'licensedProvider',
  /** Refers to the own fetch posture. */
  OwnFetch: 'ownFetch',
  /** Refers to the consented intake posture. */
  ConsentedIntake: 'consentedIntake',
} as const;

export type SourcePosture = (typeof SourcePosture)[keyof typeof SourcePosture];
/** Defines the source permission. */
export const SourcePermission = {
  /** Refers to the open permission. */
  Open: 'open',
  /** Refers to the restricted permission. */
  Restricted: 'restricted',
  /** Refers to the granted permission. */
  Granted: 'granted',
  /** Refers to the denied permission. */
  Denied: 'denied',
} as const;

export type SourcePermission = (typeof SourcePermission)[keyof typeof SourcePermission];
/** Defines how a model may process a source's posts: never, on operator runs only, or automatically. */
export const ModelProcessingMode = {
  /** Refers to the off mode. */
  Off: 'off',
  /** Refers to the manual mode. */
  Manual: 'manual',
  /** Refers to the auto mode. */
  Auto: 'auto',
} as const;

export type ModelProcessingMode = (typeof ModelProcessingMode)[keyof typeof ModelProcessingMode];
/** Defines the robots policy. */
export const RobotsPolicy = {
  /** Refers to the obey policy. */
  Obey: 'obey',
  /** Refers to the ignore policy. */
  Ignore: 'ignore',
} as const;

export type RobotsPolicy = (typeof RobotsPolicy)[keyof typeof RobotsPolicy];
/** Defines the consent basis. */
export const ConsentBasis = {
  /** Refers to the owner basis. */
  Owner: 'owner',
  /** Refers to the submitter basis. */
  Submitter: 'submitter',
  /** Refers to the none basis. */
  None: 'none',
} as const;

export type ConsentBasis = (typeof ConsentBasis)[keyof typeof ConsentBasis];
/** Defines the source state. */
export const SourceState = {
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the paused state. */
  Paused: 'paused',
  /** Refers to the unavailable state. */
  Unavailable: 'unavailable',
  /** Refers to the preview unavailable state. */
  PreviewUnavailable: 'previewUnavailable',
  /** Refers to the quota exhausted state. */
  QuotaExhausted: 'quotaExhausted',
  /** Refers to the retired state. */
  Retired: 'retired',
} as const;

export type SourceState = (typeof SourceState)[keyof typeof SourceState];
/** Defines the pipeline state. */
export const PipelineState = {
  /** Refers to the proposed state. */
  Proposed: 'proposed',
  /** Refers to the pending approval state. */
  PendingApproval: 'pendingApproval',
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the paused state. */
  Paused: 'paused',
  /** Refers to the archived state. */
  Archived: 'archived',
} as const;

export type PipelineState = (typeof PipelineState)[keyof typeof PipelineState];
/** Defines the pipeline pause reason. */
export const PipelinePauseReason = {
  /** Refers to the operator reason. */
  Operator: 'operator',
  /** Refers to the budget hard reason. */
  BudgetHard: 'budgetHard',
  /** Refers to the permission reason. */
  Permission: 'permission',
  /** Refers to the idle reason. */
  Idle: 'idle',
} as const;

export type PipelinePauseReason = (typeof PipelinePauseReason)[keyof typeof PipelinePauseReason];
/** Defines the work kind. */
export const WorkKind = {
  /** Refers to the capture kind. */
  Capture: 'capture',
  /** Refers to the post preview capture kind. */
  PostPreviewCapture: 'postPreviewCapture',
  /** Refers to the refresh kind. */
  Refresh: 'refresh',
  /** Refers to the sweep kind. */
  Sweep: 'sweep',
  /** Refers to the check kind. */
  Check: 'check',
  /** Refers to the metrics kind. */
  Metrics: 'metrics',
  /** Refers to the link kind. */
  Link: 'link',
  /** Refers to the intake kind. */
  Intake: 'intake',
  /** Refers to the post follow up capture kind. */
  PostFollowUpCapture: 'postFollowUpCapture',
  /** Refers to the post content processing kind. */
  PostContentProcessing: 'postContentProcessing',
} as const;

export type WorkKind = (typeof WorkKind)[keyof typeof WorkKind];
/** Defines the schedule mode. */
export const ScheduleMode = {
  /** Refers to the manual mode. */
  Manual: 'manual',
  /** Refers to the interval mode. */
  Interval: 'interval',
  /** Refers to the cron mode. */
  Cron: 'cron',
  /** Refers to the adaptive mode. */
  Adaptive: 'adaptive',
} as const;

export type ScheduleMode = (typeof ScheduleMode)[keyof typeof ScheduleMode];
/** Defines the ai mode. */
export const AiMode = {
  /** Refers to the off mode. */
  Off: 'off',
  /** Refers to the gaps mode. */
  Gaps: 'gaps',
  /** Refers to the full mode. */
  Full: 'full',
} as const;

export type AiMode = (typeof AiMode)[keyof typeof AiMode];
