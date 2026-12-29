import { ref, shallowRef, type Ref, type ShallowRef } from 'vue';
import { deepEqual } from '@wod-sdk-beta/fe/foundation/collections';
import { ApiFailureExtensions, ApiFailureFactory, type ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wod-sdk-beta/fe/foundation/results';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import { ReadState } from './ReadState';

/** How long a read may take before it fails as timed out (milliseconds). @internal */
const ReadTimeoutMs = 15_000;

/** How long a write may take before its result counts as unknown (milliseconds). @internal */
const WriteTimeoutMs = 60_000;

/** The statuses of a gateway that gave up on a write that may still land behind it. @internal */
const UnansweredStatuses: readonly number[] = [502, 504];

/** The signal a read takes: cancelled with `signal`, or timed out, so a hung read always ends. */
export function timed(signal?: AbortSignal): AbortSignal {
  const timeout = AbortSignal.timeout(ReadTimeoutMs);
  return signal ? AbortSignal.any([signal, timeout]) : timeout;
}

/** The failure of a write that got no answer, which may have landed. */
export const UnansweredWrite = ApiFailureFactory.create('timeout');

/** The deadline one write runs under, longer than a read's, so a hung write always ends. */
export function writeDeadline(): AbortSignal {
  return AbortSignal.timeout(WriteTimeoutMs);
}

/** Whether a failed write got no answer, so it may have landed: late, the connection dropped, or a gateway gave up. */
export function isUnansweredWrite(failure: ApiFailure, deadline: AbortSignal): boolean {
  return deadline.aborted || ApiFailureExtensions.isTransient(failure, UnansweredStatuses);
}

/** Whether the server refused the caller, which another try with the same key or sign-in cannot change. */
export function isRefused(failure: ApiFailure): boolean {
  return failure.status === HttpStatus.Unauthorized || failure.status === HttpStatus.Forbidden;
}

/** Whether a read has a value to show: its latest, or the last good one. */
export function isReadKnown(state: ReadState): boolean {
  return state === ReadState.Ready || state === ReadState.Stale;
}

/** The state after a failed read: a value already loaded stays on screen as stale. @internal */
function stateAfterFailure(previous: ReadState): ReadState {
  return isReadKnown(previous) ? ReadState.Stale : ReadState.Unavailable;
}

/** The state of a view that needs several reads: failed or loading while any of them is. */
export function combinedState(states: readonly ReadState[]): ReadState {
  const worstFirst = [ReadState.Unavailable, ReadState.Loading, ReadState.Stale];
  return worstFirst.find((state) => states.includes(state)) ?? ReadState.Ready;
}

/** Runs one request of the embedding app's client; a client that throws counts as a failed read. */
export async function settle<T>(read: () => Promise<Result<T, ApiFailure>>): Promise<Result<T, ApiFailure>> {
  try {
    return await read();
  } catch {
    return ResultExtensions.fail(ApiFailureFactory.create('protocol'));
  }
}

/** A read the console keeps on screen: its last good value, and how far the latest read got. */
export interface ReadSlot<T> {
  readonly data: ShallowRef<T>;
  readonly state: Ref<ReadState>;
  /** Whether the latest read failed for a reason another try may change. */
  readonly isRetryable: boolean;
  /** Runs a read and keeps its answer, unless `signal` was cancelled meanwhile. */
  land(signal: AbortSignal, read: () => Promise<Result<T, ApiFailure>>): Promise<Result<T, ApiFailure>>;
  /** Forgets the value, as before the first read. */
  reset(): void;
}

/** How a slot reads its answers. */
export interface ReadSlotOptions {
  /** Whether a 404 says the server has no such value, for one thing read by its id; a failed read otherwise. */
  readonly canBeMissing?: boolean;
}

export function createReadSlot<T>(empty: T, options: ReadSlotOptions = {}): ReadSlot<T> {
  const data = shallowRef(empty) as ShallowRef<T>;
  const state = ref<ReadState>(ReadState.Loading);
  let isRetryable = false;
  return {
    data,
    state,
    get isRetryable() {
      return isRetryable;
    },
    async land(signal, read) {
      const result = await settle(read);
      if (signal.aborted) return result;
      // An answer that says the same keeps the old value, so nothing on screen is drawn again for it.
      if (result.ok && !deepEqual(data.value, result.value)) data.value = result.value;
      const isMissing = options.canBeMissing && !result.ok && result.failure.status === HttpStatus.NotFound;
      state.value = result.ok ? ReadState.Ready : isMissing ? ReadState.Missing : stateAfterFailure(state.value);
      isRetryable = !result.ok && !isRefused(result.failure);
      return result;
    },
    reset() {
      data.value = empty;
      state.value = ReadState.Loading;
      isRetryable = false;
    },
  };
}

/** Runs one read at a time, so an answer from before a change can never land after it. */
export interface LatestRead {
  readonly isReading: boolean;
  /** Reads afresh, cancelling the read under way; a caller of the cancelled read waits for this one. */
  start(): Promise<void>;
  /** Waits for the read under way, or starts one. */
  join(): Promise<void>;
  cancel(): void;
}

export function createLatestRead(read: (signal: AbortSignal) => Promise<void>): LatestRead {
  let controller: AbortController | undefined;
  let current: Promise<void> | undefined;

  async function run(own: AbortController) {
    try {
      await read(own.signal);
    } finally {
      if (controller === own) current = undefined;
    }
    await current;
  }

  function start() {
    controller?.abort();
    controller = new AbortController();
    current = run(controller);
    return current;
  }

  return {
    get isReading() {
      return current !== undefined;
    },
    start,
    join: () => current ?? start(),
    cancel() {
      controller?.abort();
      controller = undefined;
      current = undefined;
    },
  };
}
