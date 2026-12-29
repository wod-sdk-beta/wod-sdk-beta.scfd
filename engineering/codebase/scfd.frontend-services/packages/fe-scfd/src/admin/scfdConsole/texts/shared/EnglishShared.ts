import { countEnglish } from '../../../../to-extract/foundation/i18n/PluralForms';

/** Contains the English words every page shares: failed reads, refused actions, notices and the language choice. */
export const EnglishShared = {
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
    sources: (count: number) => countEnglish(count, 'source'),
    sections: (count: number) => countEnglish(count, 'section'),
    publishers: (count: number) => countEnglish(count, 'publisher'),
    posts: (count: number) => countEnglish(count, 'post'),
    newPosts: (count: number) => countEnglish(count, 'new post'),
    runs: (count: number) => countEnglish(count, 'run'),
    failedRuns: (count: number) => countEnglish(count, 'failed run'),
    failures: (count: number) => countEnglish(count, 'failure'),
    pages: (count: number) => countEnglish(count, 'page'),
  },
  workerOff: 'The SCFD worker is off on this server.',
  workerOffEffect: 'Queued collections need an active worker to start.',
  /** A browser keeps a failed chunk until the page reloads, so trying again alone changes nothing. */
  languageNotLoaded: 'The language could not be loaded. Reload the page and try again.',
};

/** The shape every language of these texts has. */
export type SharedTexts = typeof EnglishShared;
