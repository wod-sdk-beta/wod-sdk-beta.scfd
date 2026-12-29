import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import {
  type RunModel,
  type ContentSourcePostFollowUpCaptureModel,
  type RunReasonType,
  RunStatus,
  type FetchOutcomeType,
} from '../../contracts';
import { toSentence } from '../../to-extract/foundation/formatters/Text';
import { wordsOfCode } from './CodeWords';
import { isActiveRun } from './ConsoleFormat';
import { consoleTexts } from './ConsoleLanguage';
import { reasonWords, stopReasonWords } from './StopReasonWords';

/** A run status in words; one this console does not know yet reads as its code split into words. */
export function statusWords(status: RunStatus): string {
  return wordsOfCode(consoleTexts().runs.statuses, status);
}

/** Whether a reason only repeats the status, as `cancelled` does. @internal */
function isSameCode(status: string, reason: string) {
  return status === reason;
}

/** How the last collection ended when it stopped short: `partial · page limit`; nothing for a clean one. */
export function lastPostFollowUpCaptureNote(collection?: ContentSourcePostFollowUpCaptureModel) {
  if (!collection || collection.status === RunStatus.Completed || isActiveRun(collection)) return '';
  const { status, reasonType } = collection;
  return [statusWords(status), reasonType && !isSameCode(status, reasonType) ? stopReasonWords(reasonType) : '']
    .filter(Boolean)
    .join(' · ');
}

/** The last-collection pill uses a dashed border when nothing was collected yet. */
export function lastPostFollowUpCaptureTone(collection?: ContentSourcePostFollowUpCaptureModel): InertPillVariant {
  return collection ? InertPillVariant.Outline : InertPillVariant.Dashed;
}

/** A failure's kind as a short label: `fetchTimeout` gives `timed out`. */
export function outcomeWords(outcome: FetchOutcomeType): string {
  return wordsOfCode(consoleTexts().runs.outcomes, outcome);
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
  return reason && isSameCode(status, reason) ? undefined : reasonWords(reason);
}
