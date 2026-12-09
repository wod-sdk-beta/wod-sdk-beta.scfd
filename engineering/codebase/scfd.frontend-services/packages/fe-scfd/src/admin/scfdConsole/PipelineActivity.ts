import { InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { type RunModel, PipelineStageKind, RunStatus, WorkType } from '../../contracts';

import { distinctReasonWords, plural } from './PostSourceWords';

export const WorkLabels: Record<WorkType, string> = {
  postPreviewCapture: 'Post Preview Capture',
  postFollowUpCapture: 'Post FollowUp Capture',
  postContentProcessing: 'Post Content Processing',
  capture: 'Full collection',
  refresh: 'Refresh',
  sweep: 'Sweep',
  check: 'Check',
  metrics: 'Metrics',
  link: 'Link',
  intake: 'Intake',
};

/**
 * Each stage's pipeline by its initials, for a row, a table cell or a chip; there its full name (`WorkLabels`) sits in
 * a tooltip and the accessible name. Headings and sentences keep the full name.
 */
export const WorkInitials: Partial<Record<WorkType, string>> = {
  postPreviewCapture: 'PPC',
  postFollowUpCapture: 'PFC',
  postContentProcessing: 'PCP',
};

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

/**
 * A run's kind in words: lowercase for a sentence, or a stage's initials when `compact` suits a row, a cell or a chip.
 * A kind without initials keeps its lowercase words either way; a legacy full collection is `collection`.
 */
export function runKindWords(kind: WorkType, compact = false) {
  if (kind === WorkType.Capture) return 'collection';
  return (compact ? WorkInitials[kind] : undefined) ?? WorkLabels[kind].toLowerCase();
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

/** Prefer work already started over a newer run waiting in the queue. */
export function activeRun(runs: readonly RunModel[]) {
  return (
    runs.find((run) => run.status === RunStatus.Running) ??
    runs.find((run) => run.status === RunStatus.Paused) ??
    runs.find((run) => run.status === RunStatus.Queued)
  );
}

/** One fact of a run's counts; `isFailure` marks the failed items, which a view tints. */
export interface RunCountPart {
  readonly text: string;
  readonly isFailure?: boolean;
}

/** What a legacy full collection found: `4 new of 23 found`, then `2 updated` when it changed posts it had. @internal */
function captureCounts(run: RunModel) {
  const added = run.newPosts ?? run.captured;
  const updated = run.newPosts === undefined ? 0 : Math.max(0, run.captured - added);
  return [
    run.discovered ? `${added} new of ${run.discovered} found` : `${added} new`,
    ...(updated ? [`${updated} updated`] : []),
  ];
}

/**
 * A run's counts by its stage, one fact each: Post Preview Capture `5 pages · 23 found`, Post FollowUp Capture
 * `4 captured · 2 unchanged`, Post Content Processing `4 processed · 2 unchanged`, a legacy collection `4 new of 23
 * found · 2 updated`; then `3 failed` when items failed. With `withReason`, why the run stopped follows, when that says
 * more than its status: `page limit`, `rate limited`.
 */
export function runCountParts(run: RunModel, withReason = false): RunCountPart[] {
  const counts =
    run.type === PipelineStageKind.PostPreviewCapture
      ? [plural(run.pages, 'page'), `${run.discovered} found`]
      : run.type === PipelineStageKind.PostContentProcessing
        ? [`${run.captured} processed`, `${run.unchanged} unchanged`]
        : run.type === WorkType.Capture
          ? captureCounts(run)
          : [`${run.captured} captured`, `${run.unchanged} unchanged`];
  const parts: RunCountPart[] = counts.map((text) => ({ text }));
  if (run.failed) parts.push({ text: `${run.failed} failed`, isFailure: true });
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
