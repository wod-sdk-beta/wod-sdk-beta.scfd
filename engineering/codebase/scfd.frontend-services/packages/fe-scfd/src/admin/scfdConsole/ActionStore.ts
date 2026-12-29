import { computed, ref, shallowRef, type ShallowRef } from 'vue';
import { NoticeTone } from '@wod-sdk-beta/fe/feedback';
import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdClient } from '../../kit';
import { isUnansweredWrite, UnansweredWrite, writeDeadline } from './ConsoleRead';
import { failureText } from './FailureText';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import type { ScfdConsoleOptions } from './ScfdConsole';

/** The failure code of a request the caller cancelled. @internal */
const CancelledCode = 'cancelled';

/** How an action reports its outcome. */
export interface ActionOptions {
  /** No success or failure notice: the caller shows the outcome inline. */
  readonly quiet?: boolean;
  /** Receives why the server refused the action, for a caller that shows it inline. */
  readonly onFailure?: (reason: string) => void;
  /** The action got no answer and may have landed: the console says so itself, and `onFailure` is not called. */
  readonly onUnanswered?: () => void;
}

/** Sends one write with the open client. */
export type WriteOperation<T> = (api: ScfdClient, signal: AbortSignal) => Promise<Result<T, ApiFailure>>;

/** The session's actions, one at a time, and what they say: `readBack` shows a write's result before it ends. */
export function createActionStore(
  options: ScfdConsoleOptions,
  client: ShallowRef<ScfdClient | null>,
  readBack: () => Promise<void>,
) {
  const pending = ref(false);
  /** Why something failed; given as a function, it is said in the language on the screen. */
  const said = shallowRef<string | (() => string) | null>(null);
  const failure = computed<string | null, string | (() => string) | null>({
    get: () => (typeof said.value === 'function' ? said.value() : said.value),
    set: (reason) => (said.value = reason),
  });
  const notice = ref<string | null>(null);
  let current: AbortController | null = null;

  /** Takes the session for one action, cancelling the one under way. */
  function begin(): AbortSignal {
    current?.abort();
    current = new AbortController();
    pending.value = true;
    return current.signal;
  }

  /** Gives the session back, unless a newer action took it. */
  function end(signal: AbortSignal) {
    if (!signal.aborted) pending.value = false;
  }

  function cancel() {
    current?.abort();
  }

  /** Reports a failure once: a danger notice on the host's feedback bus, else the session's own message. */
  function report(error: ApiFailure, title?: string) {
    if (error.code === CancelledCode) return;
    if (!options.feedback) failure.value = () => failureText(error);
    // The host of a managed sign-in answers its expiry with its own message.
    else if (!options.connectionManaged || error.status !== HttpStatus.Unauthorized)
      options.feedback.notify({
        tone: NoticeTone.Danger,
        ...(title ? { title, description: failureText(error) } : { title: failureText(error) }),
      });
  }

  /** One write at a time, ended once the pool read it back; nothing when another runs or the connection closed. */
  async function write<T>(
    operation: WriteOperation<T>,
    answered: (result: Result<T, ApiFailure>, isUnanswered: boolean) => void,
  ): Promise<Result<T, ApiFailure> | undefined> {
    if (!client.value || pending.value) return undefined;
    const api = client.value;
    const signal = begin();
    failure.value = null;
    notice.value = null;
    try {
      const deadline = writeDeadline();
      const answer = await operation(api, AbortSignal.any([signal, deadline]));
      if (signal.aborted) return undefined;
      const isUnanswered = !answer.ok && isUnansweredWrite(answer.failure, deadline);
      const result = isUnanswered ? ResultExtensions.fail(UnansweredWrite) : answer;
      answered(result, isUnanswered);
      // The next edit is built from the pool; a multi-request action or a lost answer may also have changed the server.
      await readBack();
      return result;
    } finally {
      end(signal);
    }
  }

  /** Runs one explicit mutation, never twice on repeat clicks; resolves `true` on success; `quiet` sends no notice. */
  async function mutate<T>(
    operation: WriteOperation<T>,
    success: string | (() => string | undefined),
    { quiet = false, onFailure, onUnanswered }: ActionOptions = {},
  ): Promise<boolean> {
    const result = await write(operation, (answer, isUnanswered) => {
      if (!answer.ok) {
        // No answer is no refusal: the console says it even for a quiet caller, which must not show a failed action.
        if (isUnanswered) onUnanswered?.();
        else onFailure?.(failureText(answer.failure));
        if (!quiet || isUnanswered) report(answer.failure);
        return;
      }
      const words = typeof success === 'function' ? success() : success;
      if (quiet || !words) {
        // The caller shows the change inline.
      } else if (options.feedback) options.feedback.notify({ tone: NoticeTone.Success, title: words });
      else notice.value = words;
    });
    return result?.ok === true;
  }

  return {
    pending,
    failure,
    notice,
    begin,
    end,
    cancel,
    report,
    write,
    mutate,
    /** Cancels the action under way and forgets what was said. */
    reset() {
      cancel();
      pending.value = false;
      notice.value = null;
      failure.value = null;
    },
  };
}

export type ActionStore = ReturnType<typeof createActionStore>;
