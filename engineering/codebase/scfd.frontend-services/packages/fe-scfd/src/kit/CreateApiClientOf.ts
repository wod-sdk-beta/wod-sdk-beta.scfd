import { createApiClient } from '@wod-sdk-beta/fe/foundation/http';
import { ApiKeyConstants } from '../contracts';
import type { RegistryClientOptions } from './CreateRegistryClient';

/** The slashes at the end of a base url. @internal */
const TrailingSlashes = /\/+$/;

/** The fetch that names the reader's language on every request. @internal */
function fetchIn(language: () => string, send: typeof globalThis.fetch | undefined): typeof globalThis.fetch {
  return (input, init) => {
    const headers = new Headers(init?.headers);
    headers.set('Accept-Language', language());
    return (send ?? globalThis.fetch)(input, { ...init, headers });
  };
}

/** Creates the HTTP client one SCFD client of the kit reads through; it never retries, the SDK's default. @internal */
export function createApiClientOf(options: RegistryClientOptions) {
  return createApiClient({
    baseUrl: options.baseUrl?.replace(TrailingSlashes, '') ?? '',
    ...(options.apiKey !== undefined ? { defaultHeaders: { [ApiKeyConstants.headerName]: options.apiKey } } : {}),
    ...(options.credentials !== undefined ? { credentials: options.credentials } : {}),
    ...(options.language !== undefined
      ? { fetch: fetchIn(options.language, options.fetch) }
      : options.fetch !== undefined
        ? { fetch: options.fetch }
        : {}),
    ...(options.scope !== undefined ? { scope: options.scope } : {}),
    ...(options.onUnauthorized !== undefined ? { onUnauthorized: options.onUnauthorized } : {}),
    ...(options.antiforgery !== undefined ? { antiforgery: options.antiforgery } : {}),
  });
}
