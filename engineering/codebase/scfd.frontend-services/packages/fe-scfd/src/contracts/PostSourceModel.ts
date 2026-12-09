import type {
  ModelProcessingModeType,
  RobotsPolicyType,
  PostSourceFamily,
  PostSourcePermission,
  PostSourcePosture,
  PostSourceStatus,
} from './RegistrationEnums';

/** Mirrors `PostSourceModel`: where posts come from, with its posture switches. The capability policy stays opaque here. */
export interface PostSourceModel {
  readonly id: string;
  readonly family: PostSourceFamily;
  readonly handle: string;
  /** The display name the console shows; omitted, it shows the handle. */
  readonly name?: string;
  /** The publisher the source belongs to. */
  readonly postPublisherId: string;
  /** The catalog entry that set the source up; omitted or null for a source registered by hand. */
  readonly catalogKey?: string | null;
  /** False while the source's catalog entry is off on this instance; such a source collects, processes and delivers nothing. */
  readonly isTurnedOn: boolean;
  readonly posture: PostSourcePosture;
  readonly permission: PostSourcePermission;
  /** Whether a model may read the source's text at all: `modelProcessingModeType` is not `off`. */
  readonly isAiAllowed: boolean;
  /** How a model may process the source's posts: `off`, `manual` (operator runs only) or `auto`. */
  readonly modelProcessingModeType: ModelProcessingModeType;
  readonly robotsPolicyType: RobotsPolicyType;
  readonly authority: number;
  readonly retentionClass: string;
  readonly checkPolicy?: string;
  readonly capabilityPolicy: Readonly<Record<string, unknown>>;
  readonly status: PostSourceStatus;
  readonly stateSinceUtc: string;
  readonly createdAtUtc: string;
}
