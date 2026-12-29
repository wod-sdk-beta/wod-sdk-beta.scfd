import {
  type PostProcessingModel,
  type ProcessedAttemptModel,
  type ProcessedPassModel,
  AiOutcome,
  type AiErrorKind,
  type AiFailureReasonType,
  type ExtractionStatus,
  type ProcessingPassType,
} from '../../contracts';
import { wordsOfCode } from './CodeWords';
import { consoleTable, consoleTexts } from './ConsoleLanguage';
import { costText } from './ModelAnswerWords';

/** A prompt name that carries its version: `prompt-3`. @internal */
const PromptVersion = /^prompt-(\d+)$/;

/** A pass's calls split around the one that produced its answer. */
export interface PassAttempts {
  /** The call whose answer the pass shows; none when the inference log holds no call for it. */
  readonly final?: ProcessedAttemptModel;
  /** Its number among all the pass's calls, from 1. */
  readonly number: number;
  /** Every call, the final one included. */
  readonly total: number;
  /** The other calls, oldest first. */
  readonly others: readonly ProcessedAttemptModel[];
  /** Whether every other call came before the final one. */
  readonly othersBefore: boolean;
}

/** Finds the call the answer came from: the pass's inference id, else the newest that succeeded, else the newest. */
export function attemptsOf(pass: ProcessedPassModel): PassAttempts {
  const all = pass.attempts;
  const index = (() => {
    const named = all.findIndex((attempt) => attempt.id === pass.inferenceId);
    if (named >= 0) return named;
    for (let position = all.length - 1; position >= 0; position--)
      if (all[position]!.outcome === AiOutcome.Succeeded) return position;
    return all.length - 1;
  })();
  const final = index >= 0 ? all[index] : undefined;
  return {
    final,
    number: index + 1,
    total: all.length,
    others: all.filter((_, position) => position !== index),
    othersBefore: index === all.length - 1,
  };
}

/** The words of a call's outcome. */
export const OutcomeWords: Record<AiOutcome, string> = consoleTable((texts) => texts.processing.outcomes);

/** The words of a failed call's error kind: `rateLimited` reads `rate limited`. */
export function errorKindWords(kind?: AiErrorKind) {
  return kind ? wordsOfCode(consoleTexts().processing.errorKinds, kind) : undefined;
}

/** How a pass ended, in words. */
export function passStatusWords(status: ExtractionStatus) {
  return wordsOfCode(consoleTexts().processing.statuses, status);
}

/** Why a pass has no answer, in words. */
export function failureReasonWords(reason: AiFailureReasonType) {
  return wordsOfCode(consoleTexts().processing.failureReasons, reason);
}

/** The cost of a call as the page shows it: an unpriced route's call reads `unpriced`, never `$0`. */
export function attemptCostText(attempt: Pick<ProcessedAttemptModel, 'costMicroUsd' | 'isPriced'>) {
  return attempt.isPriced ? costText(attempt.costMicroUsd) : consoleTexts().processing.passes.unpriced;
}

/** The summed cost of several calls, or none when none was priced. */
export function totalCostText(attempts: readonly ProcessedAttemptModel[]) {
  const priced = attempts.filter((attempt) => attempt.isPriced);
  return priced.length ? costText(priced.reduce((sum, attempt) => sum + attempt.costMicroUsd, 0)) : undefined;
}

/** A capture processor's id in its parts: `rental-terms@2:anthropic/claude-haiku-5-5:prompt-3`. */
export function processorOf(result: Pick<PostProcessingModel, 'processor'>) {
  const [schema = result.processor, route, prompt] = result.processor.split(':');
  const slash = route?.indexOf('/') ?? -1;
  const version = prompt?.match(PromptVersion)?.[1];
  return {
    schema,
    provider: slash > 0 ? route!.slice(0, slash) : undefined,
    model: slash > 0 ? route!.slice(slash + 1) : route,
    promptVersion: version ? Number(version) : undefined,
  };
}

/** What each pass is called on the processed post's page. */
export const PassWords: Record<ProcessingPassType, string> = consoleTable((texts) => texts.processing.passes.names);

/** What a parked pass's pill says: `Gave up after 12 tries`. */
export function parkedWords(failureCount: number) {
  return consoleTexts().processing.parked.gaveUp(failureCount);
}

/** The host verb that has SCFD try a post's pass again. */
export function retryVerbOf(postId: string, passType: ProcessingPassType) {
  return `processing rerun --posts ${postId} --use-case ${passType}`;
}

/** A run id short enough for a row: the inference id's first group, the whole id on hover. */
export function shortRunId(id?: string) {
  return id ? id.split('-')[0] : undefined;
}
