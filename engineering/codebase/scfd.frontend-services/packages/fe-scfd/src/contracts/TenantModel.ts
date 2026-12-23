import type { TenantStatus } from './RegistrationEnums';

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
