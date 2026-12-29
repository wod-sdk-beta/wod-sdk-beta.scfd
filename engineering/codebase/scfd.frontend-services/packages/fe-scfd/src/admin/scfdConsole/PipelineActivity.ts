import { capitalize } from '@wod-sdk-beta/fe/foundation/formatters';
import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import type { LucideIcon } from 'lucide-vue-next';
import { type PipelineStageModel, type RunModel, PipelineStageKind, WorkType } from '../../contracts';
import { codeToWords } from '../../to-extract/foundation/formatters/Text';
import { FlowNodeMarks } from '../../to-extract/presentation/display/flowCanvas';
import { consoleLocale, consoleTable, consoleTexts } from './ConsoleLanguage';
import { distinctReasonWords } from './RunWords';

export const WorkLabels: Record<WorkType, string> = consoleTable((texts) => texts.runs.work);

/** A kind's label; one this console does not know yet reads as its own code in words. */
export function workLabelOf(kind: WorkType): string {
  return WorkLabels[kind] ?? capitalize(codeToWords(kind));
}

/** Each stage's pipeline by its initials, with its full name (`WorkLabels`) in a tooltip and the accessible name. */
export const WorkInitials: Partial<Record<WorkType, string>> = consoleTable((texts) => texts.runs.workShort);

/** The three stages in the order a source runs them: PPC, PFC, PCP (`product/glossary.md` § Stages). */
export const StageOrder: readonly PipelineStageKind[] = [
  'postPreviewCapture',
  'postFollowUpCapture',
  'postContentProcessing',
];

/** A copy of `stages` sorted in stage order, whatever order the server sent them in. */
export function inStageOrder<T extends { readonly type: PipelineStageKind }>(stages: readonly T[]): T[] {
  return [...stages].sort((a, b) => StageOrder.indexOf(a.type) - StageOrder.indexOf(b.type));
}

/** The model a stage calls; only Post Content Processing calls one. */
export function modelOfStage(stage?: PipelineStageModel) {
  return stage?.type === PipelineStageKind.PostContentProcessing ? stage.options.model?.trim() || undefined : undefined;
}

/** A run's kind in words: lowercase for a sentence, or a stage's initials when `compact`. */
export function runKindWords(kind: WorkType, compact = false) {
  if (kind === WorkType.Capture) return consoleTexts().runs.collection;
  return (compact ? WorkInitials[kind] : undefined) ?? workLabelOf(kind).toLocaleLowerCase(consoleLocale());
}

export const RunTones = {
  queued: InertPillVariant.Info,
  running: InertPillVariant.Info,
  completed: InertPillVariant.Success,
  partial: InertPillVariant.Warning,
  failed: InertPillVariant.Danger,
  cancelled: InertPillVariant.Neutral,
  interrupted: InertPillVariant.Warning,
  paused: InertPillVariant.Warning,
} as const satisfies Record<RunModel['status'], InertPillVariant>;

/** Each status's mark, that of a step which stands the same; statuses of one tone share one. */
export const RunMarks = {
  queued: FlowNodeMarks.pending,
  running: FlowNodeMarks.running,
  completed: FlowNodeMarks.completed,
  partial: FlowNodeMarks.interrupted,
  failed: FlowNodeMarks.failed,
  cancelled: FlowNodeMarks.skipped,
  interrupted: FlowNodeMarks.interrupted,
  paused: FlowNodeMarks.interrupted,
} as const satisfies Record<RunModel['status'], LucideIcon>;

/** One fact of a run's counts; `isFailure` marks the failed items, which a view tints. */
export interface RunCountPart {
  readonly text: string;
  readonly isFailure?: boolean;
}

/** What a legacy full collection found: `4 new of 23 found`, then `2 updated`. @internal */
function captureCounts(run: RunModel) {
  const words = consoleTexts().runs.counts;
  const added = run.newPosts ?? run.captured;
  const updated = run.newPosts === undefined ? 0 : Math.max(0, run.captured - added);
  return [
    run.discovered ? words.addedOfFound(added, run.discovered) : words.added(added),
    ...(updated ? [words.updated(updated)] : []),
  ];
}

/** A run's counts by its stage, one fact each, then `3 failed`; `withReason` adds why the run stopped. */
export function runCountParts(run: RunModel, withReason = false): RunCountPart[] {
  const words = consoleTexts().runs.counts;
  const counts =
    run.type === PipelineStageKind.PostPreviewCapture
      ? [consoleTexts().shared.counts.pages(run.pages), words.found(run.discovered)]
      : run.type === PipelineStageKind.PostContentProcessing
        ? [words.processed(run.captured), words.unchanged(run.unchanged)]
        : run.type === WorkType.Capture
          ? captureCounts(run)
          : [words.captured(run.captured), words.unchanged(run.unchanged)];
  const parts: RunCountPart[] = counts.map((text) => ({ text }));
  if (run.failed) parts.push({ text: words.failed(run.failed), isFailure: true });
  const stop = withReason ? distinctReasonWords(run.status, run.completionReasonType) : undefined;
  if (stop) parts.push({ text: stop });
  return parts;
}

/** A run's counts as one line: `5 pages · 23 found · 1 failed`; see `runCountParts`. */
export function runCounts(run: RunModel, withReason = false) {
  return runCountParts(run, withReason)
    .map((part) => part.text)
    .join(' · ');
}
