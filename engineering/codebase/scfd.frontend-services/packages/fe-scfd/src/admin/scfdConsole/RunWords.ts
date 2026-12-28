import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import {
  type RunModel,
  type ContentSourcePostFollowUpCaptureModel,
  type RunReasonType,
  RunStatus,
  FetchOutcomeType,
} from '../../contracts';
import { codeToWords, toSentence } from '../../to-extract/foundation/formatters/Text';
import { isActiveRun } from './ConsoleFormat';
import { reasonWords, stopReasonWords } from './StopReasonWords';

/** A run status in words. */
export function statusWords(status: RunStatus) {
  return codeToWords(status);
}

/** How the last collection ended when it stopped short: `partial · page limit`; nothing for a clean one. */
export function lastPostFollowUpCaptureNote(collection?: ContentSourcePostFollowUpCaptureModel) {
  if (!collection || collection.status === RunStatus.Completed || isActiveRun(collection)) return '';
  const status = statusWords(collection.status);
  const reason = collection.reasonType ? stopReasonWords(collection.reasonType) : '';
  return [status, reason.toLowerCase() === status.toLowerCase() ? '' : reason].filter(Boolean).join(' · ');
}

/** The last-collection pill uses a dashed border when nothing was collected yet. */
export function lastPostFollowUpCaptureTone(collection?: ContentSourcePostFollowUpCaptureModel): InertPillVariant {
  return collection ? InertPillVariant.Outline : InertPillVariant.Dashed;
}

/** The label a failure's kind reads as, beside its own sentence. @internal */
const OutcomeWords: Readonly<Partial<Record<FetchOutcomeType, string>>> = {
  [FetchOutcomeType.FetchTimeout]: 'timed out',
  [FetchOutcomeType.Challenge]: 'bot check',
  [FetchOutcomeType.Blocked]: 'blocked',
  [FetchOutcomeType.RateLimited]: 'rate limited',
  [FetchOutcomeType.HttpError]: 'site error',
};

/** A failure's kind as a short label: `fetchTimeout` gives `timed out`. */
export function outcomeWords(outcome: FetchOutcomeType) {
  return OutcomeWords[outcome] ?? codeToWords(outcome);
}

/** A run's problem split in two: the failure's kind as a small label, and its message as its own sentence. */
export function runProblem(run: Pick<RunModel, 'fetchOutcomeType' | 'message' | 'status'>) {
  if (!run.fetchOutcomeType && !run.message) return undefined;
  return {
    label: run.fetchOutcomeType ? outcomeWords(run.fetchOutcomeType) : statusWords(run.status),
    sentence: run.message ? toSentence(run.message) : '',
  };
}

/** Why a run stopped, only when that says more than its status; `pageLimit` reads `page limit`. */
export function distinctReasonWords(status: RunStatus, reason?: RunReasonType) {
  const words = reasonWords(reason);
  return words && words.toLowerCase() !== statusWords(status).toLowerCase() ? words : undefined;
}
