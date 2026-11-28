import type {
  RunModel,
  SourceAttentionKind,
  SourceStageSummaryModel,
  SourceSummaryModel,
  SourceSummarySectionModel,
} from '../../contracts';
import type { PipelineStageKind } from '../../contracts/PipelineStagesModel';
import { RunTones, WorkLabels } from './PipelineActivity';
import {
  attentionFact,
  cadenceWords,
  OverviewWords,
  shortAgeOf,
  stageNextWords,
  stageTipLines,
  statusWords,
  type PillTone,
  type StageNextWords,
  type TipLine,
} from './SourceWords';

/** The three stages a section runs, in the order the Pipelines panel draws them. */
export const SummaryStageKinds: readonly PipelineStageKind[] = ['discover', 'harvest', 'process'];

/** How many sections the Pipelines panel shows before the rest fold behind `N more`. */
export const SummaryVisibleSections = 3;

/** What an attention row is about: a server problem, or the session's worker being off. */
export type AttentionRowKind = SourceAttentionKind | 'workerOff';

/** The source tabs that own a problem. */
export type AttentionTab = 'pipelines' | 'activity' | 'settings';

/** One row of the attention list, ready to draw: its glyph's severity, its fact, its time and the tab that owns it. */
export interface AttentionRow {
  readonly key: string;
  readonly kind: AttentionRowKind;
  readonly severity: 'warning' | 'danger';
  readonly fact: string;
  readonly at?: string;
  readonly tab: AttentionTab;
  /** The section Pipelines opens on, for a stage problem. */
  readonly pipelineId?: string;
}

/** The tab each problem belongs to: a stage's to Pipelines, runs to Activity, the host's to Settings. */
export function attentionTab(kind: AttentionRowKind): AttentionTab {
  if (kind === 'stageFailed' || kind === 'stageOverdue' || kind === 'backlog') return 'pipelines';
  if (kind === 'hostPaused' || kind === 'refusal') return 'settings';
  return 'activity';
}

const SeverityRank: Readonly<Record<AttentionRow['severity'], number>> = { danger: 0, warning: 1 };

/**
 * The attention list, most severe first: the server's rows keep their order within a severity, and the session's
 * worker-off row leads the warnings, since it holds every queued run back.
 */
export function attentionRows(
  summary: SourceSummaryModel | undefined,
  options: { readonly workerOff: boolean; readonly sectionLabel: (pipelineId: string) => string },
): AttentionRow[] {
  const rows: AttentionRow[] = options.workerOff
    ? [{ key: 'workerOff', kind: 'workerOff', severity: 'warning', fact: OverviewWords.WorkerOff, tab: 'activity' }]
    : [];
  for (const [index, row] of (summary?.attention ?? []).entries()) {
    const section = row.pipelineId ? summary?.sections.find((item) => item.pipelineId === row.pipelineId) : undefined;
    const stage = row.stageKind ? section?.stages.find((item) => item.kind === row.stageKind) : undefined;
    rows.push({
      key: `${row.kind}:${row.pipelineId ?? ''}:${row.stageKind ?? ''}:${index}`,
      kind: row.kind,
      severity: row.severity === 'danger' ? 'danger' : 'warning',
      fact: attentionFact(row, {
        ...(row.pipelineId ? { section: options.sectionLabel(row.pipelineId) } : {}),
        ...(row.stageKind ? { stage: WorkLabels[row.stageKind] } : {}),
        ...(stage?.lastRun ? { status: stage.lastRun.status } : {}),
        ...(stage?.pending !== undefined ? { pending: stage.pending } : {}),
      }),
      ...(row.at ? { at: row.at } : {}),
      tab: attentionTab(row.kind),
      ...(row.pipelineId ? { pipelineId: row.pipelineId } : {}),
    });
  }
  return rows
    .map((row, index) => ({ row, index }))
    .sort((a, b) => SeverityRank[a.row.severity] - SeverityRank[b.row.severity] || a.index - b.index)
    .map(({ row }) => row);
}

/** Why a stage puts its section first: a run in flight, a failed last run, or a schedule that is overdue or due. */
export type StageLook = 'running' | 'failed' | 'overdue' | 'due';

/** What a stage needs a look for, or nothing when it is quiet. */
export function stageLookOf(stage: SourceStageSummaryModel, now = new Date()): StageLook | undefined {
  if (stage.activeRun) return 'running';
  if (stage.lastRun?.status === 'failed' || (stage.lastRun?.status as string | undefined) === 'interrupted')
    return 'failed';
  if (stage.mode !== 'scheduled') return undefined;
  if (stage.overdue) return 'overdue';
  const due = stage.nextDueAt ? new Date(stage.nextDueAt).getTime() : Number.NaN;
  return due <= now.getTime() ? 'due' : undefined;
}

/**
 * The sections in the panel's order: those with a running, failed, overdue or due stage first, the rest after, in the
 * server's order. The first `visible` show (more when more need a look); the rest fold behind `N more`.
 */
export function summarySectionRows(
  sections: readonly SourceSummarySectionModel[],
  now = new Date(),
  visible = SummaryVisibleSections,
) {
  const needsLook = (section: SourceSummarySectionModel) =>
    section.stages.some((stage) => stageLookOf(stage, now) !== undefined);
  const first = sections.filter(needsLook);
  const ordered = [...first, ...sections.filter((section) => !needsLook(section))];
  const count = Math.max(visible, first.length);
  return { shown: ordered.slice(0, count), folded: ordered.slice(count) };
}

/** Whether every stage of every section waits for an operator, with at least one section. */
export function onlyOnDemand(sections: readonly SourceSummarySectionModel[]) {
  return (
    sections.length > 0 && sections.every((section) => section.stages.every((stage) => stage.mode !== 'scheduled'))
  );
}

/** One stage cell: the active or last run as a pill with its age, the next run, the cadence and the stacked tooltip. */
export interface StageCell {
  readonly kind: PipelineStageKind;
  readonly label: string;
  /** Absent when the section does not offer the stage. */
  readonly stage?: SourceStageSummaryModel;
  readonly result?: { readonly status: string; readonly tone: PillTone; readonly age: string };
  readonly next?: StageNextWords;
  readonly cadence?: string;
  readonly tip: TipLine[];
}

/** Draws one stage of a section: a running stage shows its active run, any other its last finished one. */
export function stageCellOf(
  section: SourceSummarySectionModel,
  kind: PipelineStageKind,
  now = new Date(),
  hint?: string,
): StageCell {
  const label = WorkLabels[kind];
  const stage = section.stages.find((item) => item.kind === kind);
  if (!stage) return { kind, label, tip: [{ text: label }, { text: 'Not offered for this section' }] };
  const run = stage.activeRun ?? stage.lastRun;
  const cadence = stage.mode === 'scheduled' ? cadenceWords(stage.every) : undefined;
  return {
    kind,
    label,
    stage,
    ...(run
      ? {
          result: {
            status: statusWords(run.status),
            tone: RunTones[run.status as RunModel['status']] ?? 'neutral',
            age: shortAgeOf(run.at, now),
          },
        }
      : {}),
    next: stageNextWords(stage, now),
    ...(cadence ? { cadence } : {}),
    tip: stageTipLines(label, stage, hint),
  };
}
