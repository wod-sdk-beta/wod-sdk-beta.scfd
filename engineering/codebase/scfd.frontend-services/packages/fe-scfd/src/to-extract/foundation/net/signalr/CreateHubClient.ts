import type { HubConnection, IHttpConnectionOptions } from '@microsoft/signalr';
import { toError } from '@wod-sdk-beta/fe/foundation/errors';
import { ConnectionState, createReconnectScheduler } from '@wod-sdk-beta/fe/foundation/net';
import type { RetryPolicy } from '@wod-sdk-beta/fe/foundation/resilience';

/** How long a connection holds before its loss starts the waits over, unless the caller says otherwise (ms). */
const DefaultSteadyMs = 60_000;

/** Configures a {@link createHubClient} call. Every member is optional. */
export interface HubClientOptions {
  /** Hears the hub's messages, each under the name the hub calls. */
  readonly handlers?: Readonly<Record<string, (...args: never[]) => void>>;
  /** Fires on every change of the connection's state; messages sent while it was not `open` are lost. */
  readonly onStateChange?: (state: ConnectionState) => void;
  /** Fires when a try to connect fails, a connection breaks or a handler throws. */
  readonly onError?: (error: Error) => void;
  /** Chooses the transport, the headers and the credentials, given the library's own names once it has loaded. */
  readonly connection?: (signalR: typeof import('@microsoft/signalr')) => IHttpConnectionOptions;
  /** The reconnect policy, or `false` to never reconnect. Default `DefaultReconnectPolicy`. */
  readonly retry?: RetryPolicy | false;
  /** How long (ms) a connection must hold for its loss to start the waits over. Default a minute. */
  readonly steadyMs?: number;
}

/** Controls a live hub connection. */
export interface HubClient {
  /** The current connection state. */
  readonly state: ConnectionState;
  /** Closes the connection for good and hands on nothing more. Idempotent. */
  close(): void;
}

/** Opens a SignalR hub and keeps it open: a failed start and a lost connection are both tried again. */
export function createHubClient(url: string, options: HubClientOptions = {}): HubClient {
  const { handlers = {}, onStateChange, onError, connection: configure, retry, steadyMs = DefaultSteadyMs } = options;
  const scheduler = createReconnectScheduler({ retry });
  let state: ConnectionState = ConnectionState.Connecting;
  let connection: HubConnection | undefined;
  let isClosed = false;
  let openedAt = 0;

  function report(error: unknown) {
    try {
      onError?.(toError(error));
    } catch {
      // A failing listener must not stop the reconnects.
    }
  }

  /** Runs a caller's function; one that throws is reported and breaks nothing here. */
  function tell(call: () => void) {
    try {
      call();
    } catch (error) {
      report(error);
    }
  }

  function setState(next: ConnectionState) {
    if (state === next) return;
    state = next;
    tell(() => onStateChange?.(next));
  }

  /** Builds the connection; the library loads only with the first one. */
  async function build() {
    const signalR = await import('@microsoft/signalr');
    const built = new signalR.HubConnectionBuilder()
      .withUrl(url, configure?.(signalR) ?? {})
      .configureLogging(signalR.LogLevel.None)
      .build();
    for (const [name, handler] of Object.entries(handlers))
      built.on(name, (...args) => {
        if (!isClosed) tell(() => handler(...(args as never[])));
      });
    built.onclose((error) => {
      if (isClosed) return;
      if (error) report(error);
      if (Date.now() - openedAt >= steadyMs) scheduler.reset();
      reopen();
    });
    return built;
  }

  function reopen() {
    if (!isClosed)
      setState(scheduler.schedule(() => void open()) ? ConnectionState.Reconnecting : ConnectionState.Closed);
  }

  async function open() {
    try {
      connection ??= await build();
      if (isClosed) return;
      await connection.start();
    } catch (error) {
      if (!isClosed) report(error);
      reopen();
      return;
    }
    // The caller closed it while it opened.
    if (isClosed) return void connection.stop().catch(() => undefined);
    openedAt = Date.now();
    setState(ConnectionState.Open);
  }

  void open();
  return {
    get state() {
      return state;
    },
    close() {
      if (isClosed) return;
      isClosed = true;
      scheduler.cancel();
      void connection?.stop().catch(() => undefined);
      setState(ConnectionState.Closed);
    },
  };
}
