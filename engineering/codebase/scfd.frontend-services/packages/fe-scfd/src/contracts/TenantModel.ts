import type { ApiKeyStatus, TenantStatus } from './RegistrationEnums';
import type { ApiKeyScopeType } from './WireVocabularies';

/** Mirrors `TenantModel`: a consuming service that holds keys and subscriptions. */
export interface TenantModel {
  readonly id: string;
  readonly slug: string;
  readonly name: string;
  readonly status: TenantStatus;
  readonly isPlatformCredentialsAllowed: boolean;
  /** The tenant's creation time in UTC. */
  readonly createdAtUtc: string;
}

/** Mirrors `ApiKeyModel`: an issued key's prefix and metadata, never its secret. */
export interface ApiKeyModel {
  readonly id: string;
  readonly tenantId: string;
  readonly name: string;
  readonly prefix: string;
  readonly scopes: readonly ApiKeyScopeType[];
  readonly status: ApiKeyStatus;
  readonly createdAtUtc: string;
  readonly expiresAtUtc?: string;
  readonly lastUsedAtUtc?: string;
  readonly revokedAtUtc?: string;
}
