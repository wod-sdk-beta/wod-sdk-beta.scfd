/** How long the first change after a quiet spell waits for others to join it (milliseconds). @internal */
const BundleMs = 250;

/** Runs one read for the changes that arrive together. */
export interface BundledRead {
  /** Asks for a read; every change noted before it starts shares it, and a later one gets the next. */
  note(): void;
  /** Forgets the changes that wait: a newer read covers them. */
  clear(): void;
}

/** Creates a bundled read whose reads start at least `gapMs` apart, so a busy engine costs no more than a poll. */
export function createBundledRead(read: () => Promise<void>, gapMs: number): BundledRead {
  let timer: ReturnType<typeof setTimeout> | undefined;
  let isNoted = false;
  let isReading = false;
  /** When the last read started (`performance.now()`, as a device clock set back would stretch the gap by hours). */
  let startedAt = -Infinity;

  function plan() {
    if (!isNoted || isReading || timer !== undefined) return;
    timer = setTimeout(() => void run(), Math.max(BundleMs, startedAt + gapMs - performance.now()));
  }

  async function run() {
    timer = undefined;
    isNoted = false;
    isReading = true;
    startedAt = performance.now();
    try {
      await read();
    } finally {
      isReading = false;
      plan();
    }
  }

  return {
    note() {
      isNoted = true;
      plan();
    },
    clear() {
      clearTimeout(timer);
      timer = undefined;
      isNoted = false;
    },
  };
}
