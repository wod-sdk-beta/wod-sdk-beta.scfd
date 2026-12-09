import type { WorkType } from './RegistrationEnums';
import type { PostSourcePostFilterDefinition } from './PostSourcePostQuery';

/**
 * The id a source's `scopeSchema` carries in its `schema` field, the backend's `PostSourceScopeSchemas.SchemaId`.
 */
export const PostSourceScopeSchemaId = 'scfd.scope.v1';

/** Defines how ready a source's adapter is on this instance. */
export const PostSourceReadinessType = {
  /** Refers to an adapter that is configured and can read. */
  Ready: 'ready',
  /** Refers to an adapter that still needs its configuration. */
  ConfigurationRequired: 'configurationRequired',
  /** Refers to an adapter that cannot be used here. */
  Unavailable: 'unavailable',
} as const;

export type PostSourceReadinessType = (typeof PostSourceReadinessType)[keyof typeof PostSourceReadinessType];

/** Safe, runtime-local adapter discovery; readiness never promises remote access. */
export interface PostSourceCapabilitiesModel {
  readonly postSourceId: string;
  readonly adapterKey?: string;
  readonly canScopeByPath?: boolean;
  readonly workTypes: readonly WorkType[];
  readonly configuration: {
    readonly displayName: string;
    readonly readinessType: PostSourceReadinessType;
    readonly message?: string;
    readonly scopeSchema: Readonly<Record<string, unknown>>;
    readonly sourceFieldsSchema?: Readonly<Record<string, unknown>>;
    readonly postFilters?: readonly PostSourcePostFilterDefinition[];
    readonly postView?: { readonly shouldShowPhotos?: boolean; readonly shouldShowSourceText?: boolean };
  };
}
