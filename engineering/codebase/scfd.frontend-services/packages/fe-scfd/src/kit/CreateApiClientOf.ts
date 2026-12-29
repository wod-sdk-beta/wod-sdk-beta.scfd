import { createApiClient } from '@wod-sdk-beta/fe/foundation/http';
import { ApiKeyConstants } from '../contracts';
import type { RegistryClientOptions } from './CreateRegistryClient';
import { readServerClock } from './ServerClock';

/** The slashes at the end of a base url. @internal */
const TrailingSlashes = /\/+$/;

/** The fetch of every request: it names the reader's language and takes the server's time off the answer. @internal */
function fetchOf({ language, fetch: send }: RegistryClientOptions): typeof globalThis.fetch {
  return async (input, init) => {
    let request = init;
    if (language !== undefined) {
      const headers = new Headers(init?.headers);
      headers.set('Accept-Language', language());
      request = { ...init, headers };
    }
    const askedAt = Date.now();
    const response = await (send ?? globalThis.fetch)(input, request);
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
