import type { RunChangedMessage } from '@wod-sdk-beta/fe-scfd/contracts';
import type { RunFeedClient, RunFeedListener } from '@wod-sdk-beta/fe-scfd/kit';

/** Creates the demo's run feed, connected from the first moment; `announce` tells its followers of a change. */
export function createDemoRunFeed() {
  const listeners = new Set<RunFeedListener>();
  const client: RunFeedClient = {
    subscribe(listener) {
      listeners.add(listener);
      listener.onConnectionChanged(true);
      return () => listeners.delete(listener);
    },
  };
  return {
    client,
    announce(message: RunChangedMessage) {
      for (const listener of listeners) listener.onRunChanged(message);
    },
  };
}
