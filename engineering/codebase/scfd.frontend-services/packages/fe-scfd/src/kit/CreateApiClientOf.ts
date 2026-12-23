import { createApiClient } from '@wod-sdk-beta/fe/foundation/http';
import { ApiKeyConstants } from '../contracts';
import type { RegistryClientOptions } from './CreateRegistryClient';

/** The slashes at the end of a base url. @internal */
const TrailingSlashes = /\/+$/;

/** Creates the HTTP client one SCFD client of the kit reads through; it never retries, the SDK's default. @internal */
export function createApiClientOf(options: RegistryClientOptions) {
  return createApiClient({
    baseUrl: options.baseUrl?.replace(TrailingSlashes, '') ?? '',
    ...(options.apiKey !== undefined ? { defaultHeaders: { [ApiKeyConstants.headerName]: options.apiKey } } : {}),
    ...(options.credentials !== undefined ? { credentials: options.credentials } : {}),
    ...(options.fetch !== undefined ? { fetch: options.fetch } : {}),
    ...(options.scope !== undefined ? { scope: options.scope } : {}),
    ...(options.onUnauthorized !== undefined ? { onUnauthorized: options.onUnauthorized } : {}),
    ...(options.antiforgery !== undefined ? { antiforgery: options.antiforgery } : {}),
  });
}
