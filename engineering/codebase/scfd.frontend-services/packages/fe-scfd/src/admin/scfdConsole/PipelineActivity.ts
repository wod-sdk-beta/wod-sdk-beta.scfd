import type { RunModel, WorkKind } from '../../contracts';
import type { PillTone } from './SourceWords';
import { plural } from './SourceWords';

export const WorkLabels: Record<WorkKind, string> = {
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

/** A stage's initials, for a narrow column or chip; its full name stays in a title or tooltip. */
export const WorkInitials: Partial<Record<WorkKind, string>> = {
  postPreviewCapture: 'PPC',
  postFollowUpCapture: 'PFC',
  postContentProcessing: 'PCP',
};

/** A run's kind in words: lowercase, or a stage's initials when `compact` suits a narrow column. */
export function runKindWords(kind: WorkKind, compact = false) {
  if (kind === 'capture') return 'collection';
  return (compact ? WorkInitials[kind] : undefined) ?? WorkLabels[kind].toLowerCase();
}

export const RunTones = {
  queued: 'info',
  running: 'info',
  completed: 'success',
  partial: 'warning',
  failed: 'danger',
  cancelled: 'neutral',
  interrupted: 'warning',
  paused: 'warning',
} as const satisfies Record<RunModel['status'], PillTone>;

/** Prefer work already started over a newer run waiting in the queue. */
export function activeRun(runs: readonly RunModel[]) {
  return (
    runs.find((run) => run.status === 'running') ??
    runs.find((run) => run.status === 'paused') ??
    runs.find((run) => run.status === 'queued')
  );
}

export function needsAttention(run?: RunModel) {
  return (
    !!run && (run.status === 'failed' || run.status === 'interrupted' || run.status === 'paused' || run.failed > 0)
  );
}

export function runCounts(run: RunModel) {
  const counts =
    run.kind === 'postPreviewCapture'
      ? [plural(run.pages, 'page'), `${run.discovered} found`]
      : run.kind === 'postContentProcessing'
        ? [`${run.captured} processed`, `${run.unchanged} unchanged`]
        : [`${run.captured} captured`, `${run.unchanged} unchanged`];
  if (run.failed) counts.push(`${run.failed} failed`);
  return counts.join(' · ');
}
