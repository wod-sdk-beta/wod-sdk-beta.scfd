import type { WorkKind } from './RegistrationEnums';
import type { SourcePostFilterDefinition } from './SourcePostQuery';

/**
 * The id a source's `scopeSchema` carries in its `schema` field, the backend's `SourceScopeSchemas.SchemaId`.
 */
export const SourceScopeSchemaId = 'scfd.scope.v1';

/** Defines how ready a source's adapter is on this instance. */
export const SourceReadiness = {
  /** Refers to an adapter that is configured and can read. */
  Ready: 'ready',
  /** Refers to an adapter that still needs its configuration. */
  ConfigurationRequired: 'configurationRequired',
  /** Refers to an adapter that cannot be used here. */
  Unavailable: 'unavailable',
} as const;

export type SourceReadiness = (typeof SourceReadiness)[keyof typeof SourceReadiness];

/** Safe, runtime-local adapter discovery; readiness never promises remote access. */
export interface SourceCapabilitiesModel {
  readonly sourceId: string;
  readonly adapterKey?: string;
  readonly supportsPathScope?: boolean;
  readonly workKinds: readonly WorkKind[];
  readonly configuration: {
    readonly displayName: string;
    readonly readiness: SourceReadiness;
    readonly message?: string;
    readonly scopeSchema: Readonly<Record<string, unknown>>;
    readonly sourceFieldsSchema?: Readonly<Record<string, unknown>>;
    readonly postFilters?: readonly SourcePostFilterDefinition[];
    readonly postView?: { readonly showPhotos?: boolean; readonly showSourceText?: boolean };
  };
}
