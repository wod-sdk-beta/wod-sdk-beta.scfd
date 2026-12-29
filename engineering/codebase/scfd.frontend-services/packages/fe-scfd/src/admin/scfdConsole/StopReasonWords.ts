import { RunReasonType } from '../../contracts';
import { wordsOfCode } from './CodeWords';
import { consoleTable, consoleTexts } from './ConsoleLanguage';

/** Each reason a run stops for, in words. */
export const RunReasonWords: Readonly<Record<RunReasonType, string>> = consoleTable((texts) => texts.runs.reasons);

/** A stop reason's words; one this console does not know yet reads as its code split into words. */
export function stopReasonWords(reason: RunReasonType): string {
  return wordsOfCode(RunReasonWords, reason);
}

/** Why a run stopped, in words: `5-page limit`. */
export function reasonWords(reason?: RunReasonType, maxPages?: number) {
  if (!reason) return undefined;
  if (reason === RunReasonType.PageLimit && maxPages) return consoleTexts().runs.pageLimitOf(maxPages);
  if (reason === RunReasonType.Exhausted) return undefined;
  return stopReasonWords(reason);
}
