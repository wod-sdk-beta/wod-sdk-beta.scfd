import { ApiFailureExtensions, type ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import { consoleTexts } from './ConsoleLanguage';
import { UnansweredWrite } from './ConsoleRead';

/** Why a request failed: what to do about it, else the server's own reason, else the generic text. */
export function failureText(failure: ApiFailure): string {
  const { signInAgain, noAnswer, failures } = consoleTexts().shared;
  if (failure === UnansweredWrite) return noAnswer;
  if (failure.status === HttpStatus.Unauthorized) return signInAgain;
  return ApiFailureExtensions.reason(failure, { fallback: failures[failure.type] });
}
