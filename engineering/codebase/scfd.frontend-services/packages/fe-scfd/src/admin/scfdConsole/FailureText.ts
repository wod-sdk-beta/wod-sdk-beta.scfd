import { ApiFailureExtensions, type ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';

/** Why a request failed: what to do about a refused session, else the server's own reason, else the generic text. */
export function failureText(failure: ApiFailure): string {
  return failure.status === HttpStatus.Unauthorized
    ? 'Sign in or reconnect to continue.'
    : ApiFailureExtensions.reason(failure);
}
