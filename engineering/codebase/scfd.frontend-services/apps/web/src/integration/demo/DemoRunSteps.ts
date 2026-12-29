import type {
  PipelineStageKind,
  RunAttemptModel,
  RunModel,
  RunOperationModel,
  RunStepModel,
} from '@wod-sdk-beta/fe-scfd/contracts';
import { RunAttemptOutcomeType, RunStatus, StepOperationStatus, WorkType } from '@wod-sdk-beta/fe-scfd/contracts';
import type { DemoSay } from './DemoTexts';

/** How long one step of a run at work takes in the demo (milliseconds). */
export const DemoStepMs = 900;

/** The items a run started in the demo works through. */
export const DemoRunItems = 2;

/** The most attempts a synthetic run answers with. @internal */
const MaxAttempts = 120;

/** How long one attempt of a finished run took at most (milliseconds). @internal */
const MaxAttemptMs = 6400;

/** The step of a failed attempt that did not get through. @internal */
const FailingStep = 1;

/** The items each step of a listing page hands on. @internal */
const PageItems = 24;

/** The steps of each stage, as `GET api/pipelines/{id}/stages` names them. */
export function demoOperationKeys(stage: PipelineStageKind, hasModel: boolean): readonly string[] {
  if (stage === WorkType.PostPreviewCapture) return ['fetch', 'parse-response', 'paginate', 'save-discoveries'];
  if (stage === WorkType.PostFollowUpCapture) return ['fetch', 'parse-response', 'normalize-capture', 'save-capture'];
  return hasModel
    ? ['load-capture', 'resolve-model', 'call-model', 'deserialize-result', 'save-result']
    : ['load-capture', 'deserialize-capture', 'process-capture', 'save-result'];
}

/** How long a run started in the demo is at work (milliseconds). */
export const demoRunMs = (keys: readonly string[]) => keys.length * DemoRunItems * DemoStepMs;

const isoOf = (ms: number) => new Date(ms).toISOString();

/** What a finished step says of itself. @internal */
function resultOf(key: string): RunOperationModel['result'] {
  const status = StepOperationStatus.Completed;
  if (key === 'fetch') return { status, output: 1, httpStatus: 200 };
  if (key === 'parse-response') return { status, input: 1, output: PageItems };
  if (key === 'save-discoveries') return { status, input: PageItems, output: PageItems };
  return key === 'paginate' ? { status, input: PageItems, output: 1 } : { status, input: 1, output: 1 };
}

/** The steps of one attempt that began at `startedAt`, as they stand at `at`. @internal */
function operationsOf(keys: readonly string[], startedAt: number, stepMs: number, at: number, failure?: string) {
  return keys.flatMap((key, index): RunOperationModel[] => {
    const start = startedAt + index * stepMs;
    const end = start + stepMs;
    if (start > at || (failure && index > FailingStep)) return [];
    const isFailing = !!failure && index === FailingStep;
    return [
      {
        key,
        startedAtUtc: isoOf(start),
        ...(end <= at
          ? {
              finishedAtUtc: isoOf(end),
              result: isFailing ? { status: StepOperationStatus.Failed, message: failure } : resultOf(key),
            }
          : {}),
      },
    ];
  });
}

/** The address one attempt worked on. @internal */
const targetOf = (run: RunModel, index: number) =>
  run.type === WorkType.PostPreviewCapture
    ? `https://demo.example/catalog?page=${index + 1}`
    : `https://demo.example/posts/${run.id.slice(-3)}-${index + 1}`;

/** A run's attempts at `at`, newest first: a run at work moves with the time, an ended one keeps its last state. */
export function demoAttemptsOf(say: DemoSay, run: RunModel, keys: readonly string[], at: number): RunAttemptModel[] {
  if (!run.startedAtUtc || !keys.length) return [];
  const started = Date.parse(run.startedAtUtc);
  const items = run.type === WorkType.PostPreviewCapture ? run.pages : run.captured + run.unchanged + run.failed;
  // A run started here counts its items at its end, so one stopped before that keeps the steps it had come to.
  const isCutOff = run.status === RunStatus.Cancelled && !items;
  const isAtWork = run.status === RunStatus.Running || isCutOff;
  const finished = Date.parse(run.finishedAtUtc ?? run.startedAtUtc);
  const seenAt = isCutOff ? finished : at;
  const itemMs = keys.length * DemoStepMs;
  const count = Math.min(MaxAttempts, isAtWork ? Math.floor((seenAt - started) / itemMs) + 1 : items || 1);
  const failures = run.status === RunStatus.Failed ? Math.max(1, run.failed) : run.failed;
  const attemptMs = isAtWork ? itemMs : Math.min(MaxAttemptMs, (finished - started) / count);
  return Array.from({ length: count }, (_, index): RunAttemptModel => {
    const startedAt = started + index * (isAtWork ? itemMs : (finished - started) / count);
    const failure = !isAtWork && index >= count - failures ? (run.message ?? say('steps.unreadable')) : undefined;
    const end = failure ? startedAt + ((FailingStep + 1) * attemptMs) / keys.length : startedAt + attemptMs;
    const isCut = isCutOff && end > seenAt;
    const isOver = !isAtWork || isCut || end <= at;
    return {
      workItemId: `${run.id}-${index}`,
      step: run.type,
      target: targetOf(run, index),
      attempt: 1,
      startedAtUtc: isoOf(startedAt),
      discovered: run.type === WorkType.PostPreviewCapture ? PageItems : 0,
      operations: operationsOf(keys, startedAt, attemptMs / keys.length, isAtWork ? seenAt : Infinity, failure),
      ...(isOver
        ? {
            finishedAtUtc: isoOf(isCut ? seenAt : end),
            outcomeType: failure
              ? (run.fetchOutcomeType ?? RunAttemptOutcomeType.HttpError)
              : isCut
                ? RunAttemptOutcomeType.Cancelled
                : RunAttemptOutcomeType.Ok,
          }
        : {}),
      ...(failure ? { message: failure } : {}),
    } as RunAttemptModel;
  }).reverse();
}

/** One row per step over `attempts`, in the order the steps first started, as `GET api/runs/{id}/steps` answers. */
export function demoStepsOf(attempts: readonly RunAttemptModel[]): RunStepModel[] {
  const operations = attempts.flatMap((attempt) =>
    (attempt.operations ?? []).map((operation, position) => ({
      operation,
      position,
      // An operation an ended attempt left open ends with it, cut off.
      finishedAtUtc: operation.finishedAtUtc ?? attempt.finishedAtUtc,
      status: operation.result?.status ?? (attempt.finishedAtUtc ? StepOperationStatus.Interrupted : undefined),
    })),
  );
  const firstOf = (key: string) => {
    const own = operations.filter((row) => row.operation.key === key);
    const startedAt = Math.min(...own.map((row) => Date.parse(row.operation.startedAtUtc)));
    return { key, own, startedAt, position: Math.min(...own.map((row) => row.position)) };
  };
  return [...new Set(operations.map((row) => row.operation.key))]
    .map(firstOf)
    .sort((a, b) => a.startedAt - b.startedAt || a.position - b.position)
    .map(({ key, own, startedAt }): RunStepModel => {
      const countOf = (status: StepOperationStatus) => own.filter((row) => row.status === status).length;
      const sumOf = (read: 'input' | 'output') => {
        const measured = own.flatMap((row) => row.operation.result?.[read] ?? []);
        return measured.length ? measured.reduce((sum, value) => sum + value, 0) : undefined;
      };
      const ended = own.flatMap((row) =>
        row.finishedAtUtc ? [{ from: Date.parse(row.operation.startedAtUtc), to: Date.parse(row.finishedAtUtc) }] : [],
      );
      const input = sumOf('input');
      const output = sumOf('output');
      return {
        key,
        completed: countOf(StepOperationStatus.Completed),
        failed: countOf(StepOperationStatus.Failed),
        skipped: countOf(StepOperationStatus.Skipped),
        running: own.length - ended.length,
        interrupted: countOf(StepOperationStatus.Interrupted),
        ...(input === undefined ? {} : { input }),
        ...(output === undefined ? {} : { output }),
        elapsed: `PT${ended.reduce((sum, { from, to }) => sum + to - from, 0) / 1000}S`,
        startedAtUtc: isoOf(startedAt),
        ...(ended.length === own.length ? { finishedAtUtc: isoOf(Math.max(...ended.map(({ to }) => to))) } : {}),
      };
    });
}
