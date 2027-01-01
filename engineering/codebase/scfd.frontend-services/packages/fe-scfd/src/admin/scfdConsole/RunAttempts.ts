import type { RunAttemptModel } from '../../contracts/PipelineStagesModel';
import { wordsOfCode } from './CodeWords';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { RunsTexts } from './texts/runs/RunsTexts';
import { webUrlOf } from './WebAddresses';

/** The query key of a fetched page's URL that carries its page number. @internal */
const PageQueryKey = 'page';

/** Digits and nothing else. @internal */
const WholeNumber = /^\d+$/;

/** The choice of an attempt picker that shows the whole run; no attempt's key equals it. */
export const WholeRun = 'run';

/** What tells one attempt of a run from the others. */
export function attemptKey(row: RunAttemptModel) {
  return `${row.workItemId}:${row.attempt}`;
}

/** An attempt's outcome in words; `Running` until it ends. */
export function attemptOutcome(value?: string) {
  const words = RunsTexts.attempts;
  return value ? wordsOfCode(words.outcomes, value) : words.running;
}

/** What an attempt worked on, in short: a page's number, or the last part of its address. */
export function attemptTarget(target: string) {
  const href = webUrlOf(target);
  if (!href) return target;
  const url = new URL(href);
  const page = url.searchParams.get(PageQueryKey);
  if (page && WholeNumber.test(page)) return RunsTexts.attempts.page(page, url.hostname);
  return url.pathname.split('/').filter(Boolean).at(-1) ?? url.hostname;
}

/** The choices of an attempt picker: the whole run where its totals are known, the latest attempt, then each. */
export function attemptChoicesOf(attempts: readonly RunAttemptModel[], hasWholeRun = false) {
  return [
    ...(hasWholeRun ? [{ value: WholeRun, label: PipelinesTexts.canvasRuns.wholeRun }] : []),
    { value: '', label: RunsTexts.attempts.followLatest },
    ...attempts.map((row) => {
      const label = `${attemptTarget(row.target)} · #${row.attempt} · ${attemptOutcome(row.outcomeType)}`;
      return { value: attemptKey(row), label, text: `${label} ${row.target}` };
    }),
  ];
}
