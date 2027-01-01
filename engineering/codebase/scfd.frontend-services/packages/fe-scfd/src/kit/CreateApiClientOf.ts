import { createApiClient } from '@wod-sdk-beta/fe/foundation/http';
import { ApiKeyConstants } from '../contracts';
import type { RegistryClientOptions } from './CreateRegistryClient';
import { readServerClock } from './ServerClock';

/** The slashes at the end of a base url. @internal */
const TrailingSlashes = /\/+$/;

/** The fetch of every request: it takes the server's time off the answer. @internal */
function fetchOf({ fetch: send }: RegistryClientOptions): typeof globalThis.fetch {
  return async (input, init) => {
    const askedAt = Date.now();
    const response = await (send ?? globalThis.fetch)(input, init);
    readServerClock(response.headers, askedAt);
    return response;
  };
}

/** Creates the HTTP client one SCFD client of the kit reads through; it never retries, the SDK's default. @internal */
export function createApiClientOf(options: RegistryClientOptions) {
  return createApiClient({
    baseUrl: options.baseUrl?.replace(TrailingSlashes, '') ?? '',
    ...(options.apiKey !== undefined ? { defaultHeaders: { [ApiKeyConstants.headerName]: options.apiKey } } : {}),
    ...(options.credentials !== undefined ? { credentials: options.credentials } : {}),
    fetch: fetchOf(options),
    ...(options.scope !== undefined ? { scope: options.scope } : {}),
    ...(options.onUnauthorized !== undefined ? { onUnauthorized: options.onUnauthorized } : {}),
    ...(options.antiforgery !== undefined ? { antiforgery: options.antiforgery } : {}),
  });
}
