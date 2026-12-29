import { ConnectionState } from '@wod-sdk-beta/fe/foundation/net';
import { BackoffStrategy, JitterStrategy, type RetryPolicy } from '@wod-sdk-beta/fe/foundation/resilience';
import { ApiKeyConstants, ScfdHubConstants, type RunChangedMessage } from '../contracts';
import { createHubClient } from '../to-extract/foundation/net/signalr/CreateHubClient';
import type { RegistryClientOptions } from './CreateRegistryClient';
import type { RunFeedClient } from './RunFeedClient';

/** The slashes at the end of a base url. @internal */
const TrailingSlashes = /\/+$/;

/** The waits between two tries to connect: a second up to a minute, spread so consoles return apart. @internal */
const ReconnectPolicy: RetryPolicy = {
  maxRetries: Infinity,
  backoff: BackoffStrategy.Exponential,
  baseDelayMs: 1000,
  maxDelayMs: 60_000,
  jitter: JitterStrategy.Equal,
};

/** Creates the run feed of the hub at `baseUrl` (same origin by default); a lost connection is opened again. */
export function createRunFeedClient({ baseUrl = '', apiKey, credentials }: RegistryClientOptions = {}): RunFeedClient {
  return {
    subscribe(listener) {
      let isConnected = false;
      const hub = createHubClient(`${baseUrl.replace(TrailingSlashes, '')}${ScfdHubConstants.path}`, {
        connection: ({ HttpTransportType }) => ({
          withCredentials: credentials === 'include',
          // A browser puts no header on a WebSocket, so a key goes by long polling.
          ...(apiKey !== undefined
            ? { transport: HttpTransportType.LongPolling, headers: { [ApiKeyConstants.headerName]: apiKey } }
            : { transport: HttpTransportType.WebSockets, skipNegotiation: true }),
        }),
        handlers: {
          [ScfdHubConstants.runChanged]: (message: RunChangedMessage) => listener.onRunChanged(message),
          [ScfdHubConstants.runsResync]: () => listener.onResync(),
        },
        onStateChange(state) {
          // The listener left, or a try failed that nothing hung on.
          if (state === ConnectionState.Closed || (state === ConnectionState.Open) === isConnected) return;
          isConnected = !isConnected;
          listener.onConnectionChanged(isConnected);
        },
        retry: ReconnectPolicy,
      });
      return hub.close;
    },
  };
}
