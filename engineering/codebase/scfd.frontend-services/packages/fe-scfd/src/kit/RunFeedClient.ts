import type { RunChangedMessage } from '../contracts';

/** Hears the run feed. */
export interface RunFeedListener {
  /** A run changed; its counters are read over REST. */
  onRunChanged(message: RunChangedMessage): void;
  /** Changes were missed, so every run is read again. */
  onResync(): void;
  /** Whether changes arrive; while they do not, the listener has to ask. */
  onConnectionChanged(isConnected: boolean): void;
}

/** Follows the run changes of one SCFD host. */
export interface RunFeedClient {
  /** Opens a connection for the listener and keeps it open until the returned function is called. */
  subscribe(listener: RunFeedListener): () => void;
}
