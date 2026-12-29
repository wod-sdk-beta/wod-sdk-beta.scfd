import type { ShallowRef } from 'vue';
import { ApiFailureFactory, type ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdClient } from '../../kit';
import { consoleLanguage } from './ConsoleLanguage';
import { timed } from './ConsoleRead';

/** Runs one tab read with the open client; it fails without one, and times out when it hangs. */
export type ConsoleClientRead = <T>(
  signal: AbortSignal | undefined,
  read: (api: ScfdClient, signal: AbortSignal) => Promise<Result<T, ApiFailure>> | undefined,
) => Promise<Result<T, ApiFailure>>;

/** Repeats a read during which another language came on the screen, so no answer lands in the old one. */
export async function inShownLanguage<TValue, TFailure>(
  read: () => Promise<Result<TValue, TFailure>>,
): Promise<Result<TValue, TFailure>> {
  for (;;) {
    const language = consoleLanguage();
    const answer = await read();
    if (language === consoleLanguage()) return answer;
  }
}

export function createConsoleClientRead(client: ShallowRef<ScfdClient | null>): ConsoleClientRead {
  return (signal, read) =>
    inShownLanguage(() => {
      const reading = client.value ? read(client.value, timed(signal)) : undefined;
      return reading ?? Promise.resolve(ResultExtensions.fail(ApiFailureFactory.create('transport')));
    });
}
