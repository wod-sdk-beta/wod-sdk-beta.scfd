/** How long the first change after a quiet spell waits for others to join it (milliseconds). @internal */
const BundleMs = 250;

/** The shortest time between two reads, so a busy engine costs no more than the poll (milliseconds). @internal */
const GapMs = 3000;

/** Runs one read for the changes that arrive together. */
export interface BundledRead {
  /** Asks for a read; every change noted before it starts shares it, and a later one gets the next. */
  note(): void;
  /** Forgets the changes that wait: a newer read covers them. */
  clear(): void;
}

export function createBundledRead(read: () => Promise<void>): BundledRead {
  let timer: ReturnType<typeof setTimeout> | undefined;
  let isNoted = false;
  let isReading = false;
  let startedAt = -Infinity;

  function plan() {
    if (!isNoted || isReading || timer !== undefined) return;
    timer = setTimeout(() => void run(), Math.max(BundleMs, startedAt + GapMs - Date.now()));
  }

  async function run() {
    timer = undefined;
    isNoted = false;
    isReading = true;
    startedAt = Date.now();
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
