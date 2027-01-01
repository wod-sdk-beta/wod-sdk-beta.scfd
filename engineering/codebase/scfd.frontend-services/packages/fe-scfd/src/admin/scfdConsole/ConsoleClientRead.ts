import type { ShallowRef } from 'vue';
import { ApiFailureFactory, type ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdClient } from '../../kit';

import { timed } from './ConsoleRead';

/** Runs one tab read with the open client; it fails without one, and times out when it hangs. */
export type ConsoleClientRead = <T>(
  signal: AbortSignal | undefined,
  read: (api: ScfdClient, signal: AbortSignal) => Promise<Result<T, ApiFailure>> | undefined,
) => Promise<Result<T, ApiFailure>>;

export function createConsoleClientRead(client: ShallowRef<ScfdClient | null>): ConsoleClientRead {
  return (signal, read) => {
    const reading = client.value ? read(client.value, timed(signal)) : undefined;
    return reading ?? Promise.resolve(ResultExtensions.fail(ApiFailureFactory.create('transport')));
  };
}
