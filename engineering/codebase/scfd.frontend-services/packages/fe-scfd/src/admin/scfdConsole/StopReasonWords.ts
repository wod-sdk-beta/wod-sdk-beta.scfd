import { RunReasonType } from '../../contracts';
import { codeToWords } from '../../to-extract/foundation/formatters/Text';

/** Each reason a run stops for, in words. */
export const RunReasonWords: Readonly<Record<RunReasonType, string>> = {
  exhausted: 'exhausted',
  noItems: 'no items',
  pageLimit: 'page limit',
  itemLimit: 'item limit',
  requestLimit: 'request limit',
  byteLimit: 'byte limit',
  timeLimit: 'time limit',
  repeatedPage: 'repeated page',
  repeatedItems: 'repeated items',
  detailFailures: 'detail failures',
  budgetHard: 'budget hard',
  quotaExhausted: 'quota exhausted',
  windowClosed: 'window closed',
  cancelled: 'cancelled',
  interrupted: 'interrupted',
  leaseExpired: 'lease expired',
  executionFailed: 'execution failed',
  sourceOutcome: 'source outcome',
};

/** A stop reason's words; one this console does not know yet reads as its code split into words. */
export function stopReasonWords(reason: RunReasonType) {
  return RunReasonWords[reason] ?? codeToWords(reason);
}

/** Why a run stopped, in words: `5-page limit`. */
export function reasonWords(reason?: RunReasonType, maxPages?: number) {
  if (!reason) return undefined;
  if (reason === RunReasonType.PageLimit && maxPages) return `${maxPages}-page limit`;
  if (reason === RunReasonType.Exhausted) return undefined;
  return stopReasonWords(reason);
}
