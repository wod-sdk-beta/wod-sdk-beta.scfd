import { computed, ref, type ShallowRef } from 'vue';
import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { createScfdClient, type ScfdClient } from '../../kit';
import type { AccessStore } from './AccessStore';
import type { ActionStore } from './ActionStore';
import type { ConsolePool } from './ConsolePool';
import { timed } from './ConsoleRead';
import { failureText } from './FailureText';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import type { ScfdConsoleOptions } from './ScfdConsole';

const ConnectionKey = 'scfd.console.connection';

/** Whether the server refused the caller, which another try with the same key or sign-in cannot change. @internal */
function isRefused(failure: ApiFailure) {
  return failure.status === HttpStatus.Unauthorized || failure.status === HttpStatus.Forbidden;
}

/** The parts of the session a connection drives. @internal */
interface ConnectionStoreParts {
  readonly client: ShallowRef<ScfdClient | null>;
  readonly access: AccessStore;
  readonly actions: ActionStore;
  readonly pool: ConsolePool;
  /** Called once a connection answered, before the pool opens. */
  readonly onConnected: () => void;
  /** Called when the connection was closed, so the other stores forget its data. */
  readonly onDisconnected: () => void;
}

/** The session's connection: the host's client, or one from an API key an opted-in tab keeps between reloads. */
export function createConnectionStore(
  options: ScfdConsoleOptions,
  { client, access, actions, pool, onConnected, onDisconnected }: ConnectionStoreParts,
) {
  const connecting = ref(client.value !== null);
  /** Whether the last connect failed for a reason other than access, keeping the client so `retryConnect` can retry. */
  const connectFailed = ref(false);
  const connected = computed(() => client.value !== null && !connecting.value && !connectFailed.value);
  let connectedApiKey = '';
  let disposed = false;

  /** Loads the visible registry; a refused key or sign-in drops the client, another failure keeps it for a retry. */
  async function initialize() {
    const api = client.value;
    if (!api) return;
    const signal = actions.begin();
    connecting.value = true;
    pool.close();
    try {
      const result = await api.listContentSources(timed(signal));
      if (signal.aborted) return;
      if (!result.ok) {
        const refused = isRefused(result.failure);
        actions.failure.value = failureText(result.failure);
        connectFailed.value = !refused;
        if (refused) {
          client.value = null;
          clearConnection();
        }
        return;
      }
      // The catalog is the operator's read, so a key the server answers it to operates SCFD.
      if (options.client === undefined && options.isOperator === undefined) {
        const catalogRead = await api.listContentSourceCatalog(timed(signal));
        if (signal.aborted) return;
        // A 500 is past the server's access check, so it too says operator; another unread catalog says nothing.
        const isBroken = !catalogRead.ok && catalogRead.failure.status === HttpStatus.InternalServerError;
        if (!catalogRead.ok && !isBroken && !isRefused(catalogRead.failure)) {
          actions.failure.value = failureText(catalogRead.failure);
          connectFailed.value = true;
          return;
        }
        access.isOperatorKey.value = catalogRead.ok || isBroken;
      }
      connectFailed.value = false;
      actions.failure.value = null;
      onConnected();
      // The pool starts its own refresh; the session shows while that data arrives.
      pool.open(api);
    } finally {
      if (!signal.aborted) connecting.value = false;
      actions.end(signal);
    }
  }

  /** Connects again with the kept client after a failed connect, such as a gateway error during a deploy. */
  function retryConnect(): Promise<void> {
    return connectFailed.value && client.value ? initialize() : Promise.resolve();
  }

  function saveConnection() {
    if (!connectedApiKey) return;
    try {
      options.connectionStorage?.setItem(ConnectionKey, JSON.stringify({ apiKey: connectedApiKey }));
    } catch {
      // A browser can block storage while allowing the current connection.
    }
  }

  function clearConnection() {
    connectedApiKey = '';
    try {
      options.connectionStorage?.removeItem(ConnectionKey);
    } catch {
      // A blocked store cannot restore a connection.
    }
  }

  async function connectWithKey(apiKey: string) {
    const current = createScfdClient({ apiKey });
    client.value = current;
    await initialize();
    if (disposed || client.value !== current) return;
    connectedApiKey = apiKey;
    saveConnection();
  }

  function restoreConnection() {
    if (options.connectionManaged || !options.connectionStorage) return;
    try {
      const stored = options.connectionStorage.getItem(ConnectionKey);
      if (!stored) return;
      const session = JSON.parse(stored) as { apiKey?: unknown } | null;
      if (typeof session?.apiKey === 'string' && session.apiKey.trim()) {
        void connectWithKey(session.apiKey);
      }
    } catch {
      clearConnection();
    }
  }

  /** Connects with an API key; only a console that owns its connection takes one. */
  async function connect(apiKey: string) {
    if (options.connectionManaged) return;
    const key = apiKey.trim();
    disconnect();
    await connectWithKey(key);
  }

  /** Cancels requests and removes the current connection and its data. */
  function disconnect() {
    clearConnection();
    actions.reset();
    pool.close();
    client.value = null;
    connectFailed.value = false;
    connecting.value = false;
    onDisconnected();
  }

  return {
    connecting,
    connectFailed,
    connected,
    connect,
    retryConnect,
    disconnect,
    /** Opens the host's client, or the connection this tab kept. */
    start() {
      if (client.value) void initialize();
      else restoreConnection();
    },
    /** Ends the session with the component that made it. */
    dispose() {
      disposed = true;
      actions.cancel();
      pool.close();
    },
  };
}
