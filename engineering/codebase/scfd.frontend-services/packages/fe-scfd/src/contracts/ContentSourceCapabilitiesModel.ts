import type { WorkType } from './RegistrationEnums';
import type { ContentSourcePostFilterDefinition } from './ContentSourcePostQuery';

/**
 * The id a source's `scopeSchema` carries in its `schema` field, the backend's `ContentSourceScopeSchemas.SchemaId`.
 */
export const ContentSourceScopeSchemaId = 'scfd.scope.v1';

/** Defines how ready a source's adapter is on this instance. */
export const ContentSourceReadinessType = {
  /** Refers to an adapter that is configured and can read. */
  Ready: 'ready',
  /** Refers to an adapter that still needs its configuration. */
  ConfigurationRequired: 'configurationRequired',
  /** Refers to an adapter that cannot be used here. */
  Unavailable: 'unavailable',
} as const;

export type ContentSourceReadinessType = (typeof ContentSourceReadinessType)[keyof typeof ContentSourceReadinessType];

/** Safe, runtime-local adapter discovery; readiness never promises remote access. */
export interface ContentSourceCapabilitiesModel {
  readonly contentSourceId: string;
  readonly adapterKey?: string;
  readonly canScopeByPath?: boolean;
  readonly workTypes: readonly WorkType[];
  readonly configuration: {
    readonly displayName: string;
    readonly readinessType: ContentSourceReadinessType;
    readonly message?: string;
    readonly scopeSchema: Readonly<Record<string, unknown>>;
    readonly sourceFieldsSchema?: Readonly<Record<string, unknown>>;
    readonly postFilters?: readonly ContentSourcePostFilterDefinition[];
    readonly postView?: { readonly shouldShowPhotos?: boolean; readonly shouldShowSourceText?: boolean };
  };
}
