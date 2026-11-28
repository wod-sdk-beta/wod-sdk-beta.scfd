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

/** One block of the attention list: the source-wide rows with no heading, or one section's rows under its label. */
export interface AttentionGroup {
  readonly key: string;
  /** The section's label, shown once as the group's heading; absent on the source-wide block. */
  readonly label?: string;
  /** The section the rows concern; absent on the source-wide block. */
  readonly pipelineId?: string;
  readonly rows: readonly AttentionRow[];
}

/** The tab each problem belongs to: a stage's to Pipelines, runs to Activity, the host's to Settings. */
export function attentionTab(kind: AttentionRowKind): AttentionTab {
  if (kind === 'stageFailed' || kind === 'backlog') return 'pipelines';
  if (kind === 'hostPaused' || kind === 'refusal') return 'settings';
  return 'activity';
}

/** The rows about the whole source, whatever section the server names; a row without a section is one too. */
const SourceWideKinds: ReadonlySet<AttentionRowKind> = new Set([
  'workerOff',
  'hostPaused',
  'refusal',
  'runsNeedAttention',
]);

const SeverityRank: Readonly<Record<AttentionRow['severity'], number>> = { danger: 0, warning: 1 };

/** A row's time for ordering, newest highest; a row without one sorts after those with one. @internal */
function timeOf(at?: string) {
  const time = at ? Date.parse(at) : Number.NaN;
  return Number.isNaN(time) ? Number.NEGATIVE_INFINITY : time;
}

interface Ranked {
  readonly row: AttentionRow;
  readonly index: number;
}

/** Most severe first, the worker-off row leading the warnings since it holds every queued run back, then newest first;
 * ties keep the server's order. @internal */
function byRow(a: Ranked, b: Ranked) {
  return (
    SeverityRank[a.row.severity] - SeverityRank[b.row.severity] ||
    Number(b.row.kind === 'workerOff') - Number(a.row.kind === 'workerOff') ||
    timeOf(b.row.at) - timeOf(a.row.at) ||
    a.index - b.index
  );
}

/**
 * The attention list as drawn. The source-wide rows come first, with no heading: the worker, the host's pause and
 * refusal, the runs needing attention and any row without a section. Then one group per section, its label once as
 * the heading and its rows without it. Groups go worst severity first, then the newest row first; rows within a group
 * the same way.
 */
export function attentionGroups(
  summary: SourceSummaryModel | undefined,
  options: { readonly workerOff: boolean; readonly sectionLabel: (pipelineId: string) => string },
): AttentionGroup[] {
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
        ...(row.stageKind ? { stage: WorkLabels[row.stageKind] } : {}),
        ...(stage?.pending !== undefined ? { pending: stage.pending } : {}),
      }),
      ...(row.at ? { at: row.at } : {}),
      tab: attentionTab(row.kind),
      ...(row.pipelineId ? { pipelineId: row.pipelineId } : {}),
    });
  }

  const wide: Ranked[] = [];
  const sections = new Map<string, Ranked[]>();
  for (const [index, row] of rows.entries()) {
    const id = row.pipelineId;
    if (!id || SourceWideKinds.has(row.kind)) wide.push({ row, index });
    else sections.set(id, [...(sections.get(id) ?? []), { row, index }]);
  }
  const grouped = [...sections].map(([pipelineId, items]) => {
    const sorted = [...items].sort(byRow);
    return {
      pipelineId,
      sorted,
      newest: Math.max(...sorted.map(({ row }) => timeOf(row.at))),
      first: Math.min(...sorted.map(({ index }) => index)),
    };
  });
  grouped.sort(
    (a, b) =>
      SeverityRank[a.sorted[0]!.row.severity] - SeverityRank[b.sorted[0]!.row.severity] ||
      b.newest - a.newest ||
      a.first - b.first,
  );
  return [
    ...(wide.length ? [{ key: 'source', rows: [...wide].sort(byRow).map(({ row }) => row) }] : []),
    ...grouped.map(({ pipelineId, sorted }) => ({
      key: `section:${pipelineId}`,
      label: options.sectionLabel(pipelineId),
      pipelineId,
      rows: sorted.map(({ row }) => row),
    })),
  ];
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
