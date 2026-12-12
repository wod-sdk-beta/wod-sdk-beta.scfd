import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ApiFailureExtensions } from '@wod-sdk-beta/fe/foundation/http';

/** The server's own reason for a failure when it sent one, else the generic text. */
export function failureText(failure: ApiFailure): string {
  return ApiFailureExtensions.reason(failure);
}
