import { countNoun } from '../../../../to-extract/foundation/formatters/Count';

/** Contains the English words every page shares: failed reads, refused actions and notices. */
export const SharedTexts = {
  retry: 'Retry',
  /** The retry button's name; `what` is the subject of the failed read: `The pipelines`. */
  retryOf: (what: string) => `Retry: ${what}`,
  notLoaded: (what: string) => `${what} could not be loaded.`,
  notRefreshed: (what: string) => `${what} could not be refreshed. This is the last good read.`,
  viewLoading: 'Loading…',
  /** A tab whose code did not load, as the subject of `notLoaded`. */
  view: 'This part of the page',
  workspaceNotRefreshed: 'Could not refresh the workspace.',
  signInAgain: 'Sign in or reconnect to continue.',
  /** A write that got no answer and may have landed. */
  noAnswer: 'No answer came back, so the result is unknown. Check what is on screen before trying again.',
  /** Why a request failed when the server gave no reason, by the failure's type. */
  failures: {
    validation: 'The value is invalid.',
    unavailable: 'The operation is unavailable.',
    unauthorized: 'Sign in to continue.',
    forbidden: 'The operation is not permitted.',
    notFound: 'The requested item was not found.',
    conflict: 'The operation conflicts with the current state.',
    cancelled: 'The operation was cancelled.',
    timeout: 'The operation timed out.',
    unexpected: 'The operation could not be completed.',
  },
  /** A counted noun that stands alone; inside a sentence the sentence counts for itself. */
  counts: {
    sources: (count: number) => countNoun(count, 'source'),
    sections: (count: number) => countNoun(count, 'section'),
    publishers: (count: number) => countNoun(count, 'publisher'),
    posts: (count: number) => countNoun(count, 'post'),
    newPosts: (count: number) => countNoun(count, 'new post'),
    runs: (count: number) => countNoun(count, 'run'),
    failedRuns: (count: number) => countNoun(count, 'failed run'),
    failures: (count: number) => countNoun(count, 'failure'),
    pages: (count: number) => countNoun(count, 'page'),
  },
  workerOff: 'The SCFD worker is off on this server.',
  workerOffEffect: 'Queued collections need an active worker to start.',
};
