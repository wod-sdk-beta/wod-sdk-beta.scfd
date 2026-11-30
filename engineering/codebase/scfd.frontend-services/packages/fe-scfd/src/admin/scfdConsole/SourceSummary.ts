import type { SourceAttentionKind, SourceSummaryModel } from '../../contracts';
import type { PipelineStageKind } from '../../contracts/PipelineStagesModel';
import { WorkLabels } from './PipelineActivity';
import { attentionFact, OverviewWords } from './SourceWords';

/** The three stages a section runs, in the order a day's runs are counted and named. */
export const SummaryStageKinds: readonly PipelineStageKind[] = [
  'postPreviewCapture',
  'postFollowUpCapture',
  'postContentProcessing',
];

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

/** The tab each problem belongs to: a stage's to Pipelines, a run's to Runs, the host's to Settings. */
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
        ...(stage?.failed !== undefined ? { failed: stage.failed } : {}),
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
