/** Defines whether a tenant is active or suspended. */
export const TenantStatus = {
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the suspended state. */
  Suspended: 'suspended',
} as const;

export type TenantStatus = (typeof TenantStatus)[keyof typeof TenantStatus];
/** Defines the api key state. */
export const ApiKeyStatus = {
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the revoked state. */
  Revoked: 'revoked',
} as const;

export type ApiKeyStatus = (typeof ApiKeyStatus)[keyof typeof ApiKeyStatus];
/** Defines the source family. */
export const PostSourceFamily = {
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

export type PostSourceFamily = (typeof PostSourceFamily)[keyof typeof PostSourceFamily];
/** Defines the source posture. */
export const PostSourcePosture = {
  /** Refers to the official posture. */
  Official: 'official',
  /** Refers to the licensed provider posture. */
  LicensedProvider: 'licensedProvider',
  /** Refers to the own fetch posture. */
  OwnFetch: 'ownFetch',
  /** Refers to the consented intake posture. */
  ConsentedIntake: 'consentedIntake',
} as const;

export type PostSourcePosture = (typeof PostSourcePosture)[keyof typeof PostSourcePosture];
/** Defines the source permission. */
export const PostSourcePermission = {
  /** Refers to the open permission. */
  Open: 'open',
  /** Refers to the restricted permission. */
  Restricted: 'restricted',
  /** Refers to the granted permission. */
  Granted: 'granted',
  /** Refers to the denied permission. */
  Denied: 'denied',
} as const;

export type PostSourcePermission = (typeof PostSourcePermission)[keyof typeof PostSourcePermission];
/** Defines how a model may process a source's posts: never, on operator runs only, or automatically. */
export const ModelProcessingModeType = {
  /** Refers to the off mode. */
  Off: 'off',
  /** Refers to the manual mode. */
  Manual: 'manual',
  /** Refers to the auto mode. */
  Auto: 'auto',
} as const;

export type ModelProcessingModeType = (typeof ModelProcessingModeType)[keyof typeof ModelProcessingModeType];
/** Defines the robots policy. */
export const RobotsPolicyType = {
  /** Refers to the obey policy. */
  Obey: 'obey',
  /** Refers to the ignore policy. */
  Ignore: 'ignore',
} as const;

export type RobotsPolicyType = (typeof RobotsPolicyType)[keyof typeof RobotsPolicyType];
/** Defines the source state. */
export const PostSourceStatus = {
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

export type PostSourceStatus = (typeof PostSourceStatus)[keyof typeof PostSourceStatus];
/** Defines the pipeline state. */
export const PipelineStatus = {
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

export type PipelineStatus = (typeof PipelineStatus)[keyof typeof PipelineStatus];
/** Defines the pipeline pause reason. */
export const PipelinePauseReasonType = {
  /** Refers to the operator reason. */
  Operator: 'operator',
  /** Refers to the budget hard reason. */
  BudgetHard: 'budgetHard',
  /** Refers to the permission reason. */
  Permission: 'permission',
  /** Refers to the idle reason. */
  Idle: 'idle',
} as const;

export type PipelinePauseReasonType = (typeof PipelinePauseReasonType)[keyof typeof PipelinePauseReasonType];
/** Defines the work kind. */
export const WorkType = {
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

export type WorkType = (typeof WorkType)[keyof typeof WorkType];
/** Defines the schedule mode. */
export const ScheduleModeType = {
  /** Refers to the manual mode. */
  Manual: 'manual',
  /** Refers to the interval mode. */
  Interval: 'interval',
  /** Refers to the cron mode. */
  Cron: 'cron',
  /** Refers to the adaptive mode. */
  Adaptive: 'adaptive',
} as const;

export type ScheduleModeType = (typeof ScheduleModeType)[keyof typeof ScheduleModeType];
/** Defines the ai mode. */
export const AiModeType = {
  /** Refers to the off mode. */
  Off: 'off',
  /** Refers to the gaps mode. */
  Gaps: 'gaps',
  /** Refers to the full mode. */
  Full: 'full',
} as const;

export type AiModeType = (typeof AiModeType)[keyof typeof AiModeType];
