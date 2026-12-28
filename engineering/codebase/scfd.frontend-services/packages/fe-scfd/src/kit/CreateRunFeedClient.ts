import type { HubConnection } from '@microsoft/signalr';
import {
  BackoffStrategy,
  computeRetryDelay,
  JitterStrategy,
  type RetryPolicy,
} from '@wod-sdk-beta/fe/foundation/resilience';
import { ApiKeyConstants, ScfdHubConstants, type RunChangedMessage } from '../contracts';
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

/** A connection that held this long was a good one, so its loss starts the waits over (milliseconds). @internal */
const SteadyMs = 60_000;

/** Builds the hub's connection; SignalR loads only with the first one. @internal */
async function connectionOf({ baseUrl = '', apiKey, credentials }: RegistryClientOptions): Promise<HubConnection> {
  const { HttpTransportType, HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr');
  return new HubConnectionBuilder()
    .withUrl(`${baseUrl.replace(TrailingSlashes, '')}${ScfdHubConstants.path}`, {
      withCredentials: credentials === 'include',
      // A browser puts no header on a WebSocket, so a key goes by long polling.
      ...(apiKey !== undefined
        ? { transport: HttpTransportType.LongPolling, headers: { [ApiKeyConstants.headerName]: apiKey } }
        : { transport: HttpTransportType.WebSockets, skipNegotiation: true }),
    })
    .configureLogging(LogLevel.None)
    .build();
}

/** Creates the run feed of the hub at `baseUrl` (same origin by default); a lost connection is opened again. */
export function createRunFeedClient(options: RegistryClientOptions = {}): RunFeedClient {
  return {
    subscribe(listener) {
      let connection: HubConnection | undefined;
      let isClosed = false;
      let failures = 0;
      let openedAt = 0;
      let timer: ReturnType<typeof setTimeout> | undefined;

      async function build() {
        const built = await connectionOf(options);
        built.on(ScfdHubConstants.runChanged, (message: RunChangedMessage) => listener.onRunChanged(message));
        built.on(ScfdHubConstants.runsResync, () => listener.onResync());
        built.onclose(() => {
          if (isClosed) return;
          if (Date.now() - openedAt >= SteadyMs) failures = 0;
          listener.onConnectionChanged(false);
          retry();
        });
        return built;
      }

      async function open() {
        try {
          connection ??= await build();
          if (isClosed) return;
          await connection.start();
        } catch {
          retry();
          return;
        }
        // The listener left while the connection opened.
        if (isClosed) return void connection.stop();
        openedAt = Date.now();
        listener.onConnectionChanged(true);
      }

      function retry() {
        if (!isClosed) timer = setTimeout(() => void open(), computeRetryDelay(ReconnectPolicy, ++failures));
      }

      void open();
      return () => {
        isClosed = true;
        clearTimeout(timer);
        void connection?.stop();
      };
    },
  };
}
