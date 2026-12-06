import type { WorkKind } from './RegistrationEnums';
import type { PostSourcePostFilterDefinition } from './PostSourcePostQuery';

/**
 * The id a source's `scopeSchema` carries in its `schema` field, the backend's `PostSourceScopeSchemas.SchemaId`.
 */
export const PostSourceScopeSchemaId = 'scfd.scope.v1';

/** Defines how ready a source's adapter is on this instance. */
export const PostSourceReadiness = {
  /** Refers to an adapter that is configured and can read. */
  Ready: 'ready',
  /** Refers to an adapter that still needs its configuration. */
  ConfigurationRequired: 'configurationRequired',
  /** Refers to an adapter that cannot be used here. */
  Unavailable: 'unavailable',
} as const;

export type PostSourceReadiness = (typeof PostSourceReadiness)[keyof typeof PostSourceReadiness];

/** Safe, runtime-local adapter discovery; readiness never promises remote access. */
export interface PostSourceCapabilitiesModel {
  readonly postSourceId: string;
  readonly adapterKey?: string;
  readonly canScopeByPath?: boolean;
  readonly workKinds: readonly WorkKind[];
  readonly configuration: {
    readonly displayName: string;
    readonly readiness: PostSourceReadiness;
    readonly message?: string;
    readonly scopeSchema: Readonly<Record<string, unknown>>;
    readonly sourceFieldsSchema?: Readonly<Record<string, unknown>>;
    readonly postFilters?: readonly PostSourcePostFilterDefinition[];
    readonly postView?: { readonly shouldShowPhotos?: boolean; readonly shouldShowSourceText?: boolean };
  };
}
