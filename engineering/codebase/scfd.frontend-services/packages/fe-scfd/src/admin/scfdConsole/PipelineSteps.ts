import {
  Braces,
  Cpu,
  Database,
  FileDown,
  FileJson,
  Globe,
  KeyRound,
  ListFilter,
  Repeat2,
  Save,
  ScanSearch,
  Sparkles,
  Workflow,
  type LucideIcon,
} from 'lucide-vue-next';
import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import type { RunAttemptModel, RunOperationModel, RunStepModel } from '../../contracts/PipelineStagesModel';
import { MillisecondsPerMinute, MillisecondsPerSecond } from '../../to-extract/foundation/datetime/TimeUnits';
import { formatMeasuredDuration } from '../../to-extract/foundation/formatters/Duration';
import { minutesOf } from './CollectionScheduleWords';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { DurationSymbols } from './DateWords';
import { OperationState } from './OperationState';
import { stepName } from './PipelineCanvasWords';

/** The step that calls the model. */
export const CallModel = 'call-model';

/** A step's icon and its colour. @internal */
interface StepLook {
  readonly icon: LucideIcon;
  readonly color: string;
}

/** The look of each step a source or a processor names. @internal */
const StepLooks: Readonly<Partial<Record<string, StepLook>>> = {
  'prepare-authentication': { icon: KeyRound, color: 'text-warning' },
  fetch: { icon: Globe, color: 'text-info' },
  'parse-response': { icon: Braces, color: 'text-warning' },
  'deserialize-response': { icon: FileJson, color: 'text-warning' },
  'inspect-link': { icon: ScanSearch, color: 'text-info' },
  paginate: { icon: Repeat2, color: 'text-primary' },
  'save-discoveries': { icon: Database, color: 'text-success' },
  'normalize-capture': { icon: ListFilter, color: 'text-primary' },
  'save-capture': { icon: Save, color: 'text-success' },
  'resolve-model': { icon: Cpu, color: 'text-info' },
  'load-capture': { icon: FileDown, color: 'text-info' },
  'deserialize-capture': { icon: FileJson, color: 'text-warning' },
  'process-capture': { icon: ListFilter, color: 'text-primary' },
  [CallModel]: { icon: Sparkles, color: 'text-primary' },
  'deserialize-result': { icon: FileJson, color: 'text-warning' },
  'save-result': { icon: Save, color: 'text-success' },
};

/** The look of a step this console does not know. @internal */
const UnknownStep: StepLook = { icon: Workflow, color: 'text-muted-foreground' };

/** The tint of a step's state pill. */
export const StepTones: Readonly<Record<OperationState, InertPillVariant>> = {
  [OperationState.Planned]: InertPillVariant.Neutral,
  [OperationState.Pending]: InertPillVariant.Neutral,
  [OperationState.Running]: InertPillVariant.Info,
  [OperationState.Completed]: InertPillVariant.Success,
  [OperationState.Failed]: InertPillVariant.Danger,
  [OperationState.Skipped]: InertPillVariant.Neutral,
  [OperationState.Interrupted]: InertPillVariant.Warning,
};

/** One step of a stage: the recorded operation, what the whole run did at it, or its place in the plan. */
export interface PipelineStep extends StepLook {
  /** The key and its occurrence, so a planned step keeps its id once it is recorded. */
  readonly id: string;
  readonly key: string;
  readonly operation?: RunOperationModel | undefined;
  /** What the step did over the whole run, where that is shown. */
  readonly total?: RunStepModel | undefined;
  /** Why the step last failed in the whole run, in the words of an attempt. */
  readonly failure?: string | undefined;
  readonly state: OperationState;
  readonly label: string;
}

/** What the steps of a stage are drawn from. */
export interface PipelineStepsInput {
  /** The steps the stage plans, in order. */
  readonly operationKeys: readonly string[];
  /** The operations one attempt recorded, in order. */
  readonly operations: readonly RunOperationModel[];
  /** The state of a planned step not recorded; without it such a step is left out, and one already passed is skipped. */
  readonly unrecorded?: OperationState | undefined;
}

/** The plan's keys with what was recorded of them, a repeated or unplanned key after the one it followed. @internal */
function slotsOf<T extends { readonly key: string }>(operationKeys: readonly string[], recorded: readonly T[]) {
  const slots: { key: string; record?: T }[] = [...new Set(operationKeys)].map((key) => ({ key }));
  /** The place of the record that came last. */
  let last = -1;
  for (const record of recorded) {
    const planned = slots.findIndex((slot) => slot.key === record.key && !slot.record);
    if (planned >= 0) {
      slots[planned] = { key: record.key, record };
      last = planned;
    } else {
      last += 1;
      slots.splice(last, 0, { key: record.key, record });
    }
  }
  return { slots, last };
}

/** The steps in the plan's order, a repeated or unplanned one after the step it followed. */
export function pipelineStepsOf({ operationKeys, operations, unrecorded }: PipelineStepsInput): PipelineStep[] {
  const { slots, last } = slotsOf(operationKeys, operations);
  const occurrences = new Map<string, number>();
  return slots.flatMap(({ key, record: operation }, index) => {
    const waiting = unrecorded === OperationState.Pending && index < last ? OperationState.Skipped : unrecorded;
    const state = operation ? (operation.result?.status ?? OperationState.Running) : waiting;
    if (!state) return [];
    const occurrence = (occurrences.get(key) ?? 0) + 1;
    occurrences.set(key, occurrence);
    return [
      { id: `${key}:${occurrence}`, key, operation, state, label: stepName(key), ...(StepLooks[key] ?? UnknownStep) },
    ];
  });
}

/** What the steps of a whole run are drawn from. */
export interface RunStepsInput {
  /** The steps the stage plans, in order. */
  readonly operationKeys: readonly string[];
  readonly totals: readonly RunStepModel[];
  /** The run's loaded attempts, newest first: they are read oftener than the totals, and only they say why. */
  readonly attempts: readonly RunAttemptModel[];
  readonly isActive: boolean;
}

/** Where a step of a whole run stands; more failures than successes make it failed, fewer are only counted. @internal */
function totalStateOf({ completed, failed, skipped, interrupted }: RunStepModel, isActive: boolean): OperationState {
  if (failed > completed) return OperationState.Failed;
  if (completed) return OperationState.Completed;
  if (interrupted) return OperationState.Interrupted;
  if (skipped) return OperationState.Skipped;
  return isActive ? OperationState.Running : OperationState.Interrupted;
}

/** The steps of a whole run in the plan's order, each with its totals. */
export function runStepsOf({ operationKeys, totals, attempts, isActive }: RunStepsInput): PipelineStep[] {
  const { slots } = slotsOf(operationKeys, totals);
  const open = isActive ? attempts.filter((attempt) => !attempt.finishedAtUtc) : [];
  const isAtWork = (key: string) =>
    open.some(({ operations }) => operations?.some((row) => row.key === key && !row.finishedAtUtc));
  const last = slots.reduce((reached, { key, record }, index) => (record || isAtWork(key) ? index : reached), -1);
  return slots.map(({ key, record: total }, index) => {
    const unrecorded = isActive && index > last ? OperationState.Pending : OperationState.Skipped;
    const failure = total?.failed
      ? attempts
          .flatMap(({ operations }) => operations ?? [])
          .find((row) => row.key === key && row.result?.status === OperationState.Failed && row.result.message)
      : undefined;
    return {
      id: `${key}:1`,
      key,
      total,
      failure: failure?.result?.message,
      state: isAtWork(key) ? OperationState.Running : total ? totalStateOf(total, isActive) : unrecorded,
      label: stepName(key),
      ...(StepLooks[key] ?? UnknownStep),
    };
  });
}

/** How long a step took: `850 ms`, `12.3 s`, `4m 12s`. @internal */
function elapsedWords(ms: number): string {
  const { elapsed } = PipelinesTexts;
  if (ms < MillisecondsPerSecond) return elapsed.milliseconds(ms);
  return ms < MillisecondsPerMinute
    ? elapsed.seconds(ms / MillisecondsPerSecond)
    : formatMeasuredDuration(ms, DurationSymbols);
}

/** How long a finished operation took, or nothing. */
export function operationElapsed(operation?: RunOperationModel): string {
  if (!operation?.finishedAtUtc) return '';
  return elapsedWords(Math.max(0, Date.parse(operation.finishedAtUtc) - Date.parse(operation.startedAtUtc)));
}

/** How long a step's ended operations took together over the whole run, or nothing while none has ended. */
export function totalElapsed(total: RunStepModel): string {
  if (!(total.completed || total.failed || total.skipped || total.interrupted)) return '';
  return elapsedWords(Math.round((minutesOf(total.elapsed) ?? 0) * MillisecondsPerMinute));
}
