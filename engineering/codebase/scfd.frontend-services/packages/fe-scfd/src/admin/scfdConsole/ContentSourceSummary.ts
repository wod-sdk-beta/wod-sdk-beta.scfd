import {
  type ContentSourceSummaryModel,
  ContentSourceAttentionSeverityLevel,
  ContentSourceAttentionType,
} from '../../contracts';
import { workLabelOf } from './PipelineActivity';
import { attentionFact, OverviewWords } from './OverviewWords';
import { ContentSourceTab } from './ContentSourceTab';

/** The source tabs that own a problem. */
export type AttentionTab =
  typeof ContentSourceTab.Pipelines | typeof ContentSourceTab.Runs | typeof ContentSourceTab.Settings;

/** One row of the attention list, ready to draw: its glyph's severity, its fact, its time and the tab that owns it. */
export interface AttentionRow {
  readonly key: string;
  readonly kind: ContentSourceAttentionType;
  readonly severity: ContentSourceAttentionSeverityLevel;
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
export function attentionTab(kind: ContentSourceAttentionType): AttentionTab {
  if (kind === ContentSourceAttentionType.StageFailed || kind === ContentSourceAttentionType.Backlog)
    return ContentSourceTab.Pipelines;
  if (kind === ContentSourceAttentionType.HostPaused || kind === ContentSourceAttentionType.Refusal)
    return ContentSourceTab.Settings;
  return ContentSourceTab.Runs;
}

/** The rows about the whole source, whatever section the server names; a row without a section is one too. */
const ContentSourceWideKinds: ReadonlySet<ContentSourceAttentionType> = new Set([
  ContentSourceAttentionType.WorkerOff,
  ContentSourceAttentionType.HostPaused,
  ContentSourceAttentionType.Refusal,
  ContentSourceAttentionType.RunsNeedAttention,
]);

const SeverityRank: Readonly<Record<AttentionRow['severity'], number>> = {
  [ContentSourceAttentionSeverityLevel.Danger]: 0,
  [ContentSourceAttentionSeverityLevel.Warning]: 1,
};

/** A row's time for ordering, newest highest; a row without one sorts after those with one. @internal */
function timeOf(at?: string) {
  const time = at ? Date.parse(at) : Number.NaN;
  return Number.isNaN(time) ? Number.NEGATIVE_INFINITY : time;
}

interface Ranked {
  readonly row: AttentionRow;
  readonly index: number;
}

/** Most severe first, then newest first; ties keep the server's order. @internal */
function byRow(a: Ranked, b: Ranked) {
  return (
    SeverityRank[a.row.severity] - SeverityRank[b.row.severity] ||
    Number(b.row.kind === ContentSourceAttentionType.WorkerOff) -
      Number(a.row.kind === ContentSourceAttentionType.WorkerOff) ||
    timeOf(b.row.at) - timeOf(a.row.at) ||
    a.index - b.index
  );
}

/** The attention list as drawn: the source-wide rows first with no heading, then one group per section, worst first. */
export function attentionGroups(
  summary: ContentSourceSummaryModel | undefined,
  options: { readonly workerOff: boolean; readonly sectionLabel: (pipelineId: string) => string },
): AttentionGroup[] {
  const rows: AttentionRow[] = options.workerOff
    ? [
        {
          key: ContentSourceAttentionType.WorkerOff,
          kind: ContentSourceAttentionType.WorkerOff,
          severity: ContentSourceAttentionSeverityLevel.Warning,
          fact: OverviewWords.WorkerOff,
          tab: ContentSourceTab.Runs,
        },
      ]
    : [];
  for (const [index, row] of (summary?.attention ?? []).entries()) {
    const section = row.pipelineId ? summary?.sections.find((item) => item.pipelineId === row.pipelineId) : undefined;
    const stage = row.stageType ? section?.stages.find((item) => item.type === row.stageType) : undefined;
    rows.push({
      key: `${row.type}:${row.pipelineId ?? ''}:${row.stageType ?? ''}:${index}`,
      kind: row.type,
      severity:
        row.severityLevel === ContentSourceAttentionSeverityLevel.Danger
          ? ContentSourceAttentionSeverityLevel.Danger
          : ContentSourceAttentionSeverityLevel.Warning,
      fact: attentionFact(row, {
        ...(row.stageType ? { stage: workLabelOf(row.stageType) } : {}),
        ...(stage?.pending !== undefined ? { pending: stage.pending } : {}),
        ...(stage?.failed !== undefined ? { failed: stage.failed } : {}),
      }),
      ...(row.at ? { at: row.at } : {}),
      tab: attentionTab(row.type),
      ...(row.pipelineId ? { pipelineId: row.pipelineId } : {}),
    });
  }

  const wide: Ranked[] = [];
  const sections = new Map<string, Ranked[]>();
  for (const [index, row] of rows.entries()) {
    const id = row.pipelineId;
    if (!id || ContentSourceWideKinds.has(row.kind)) wide.push({ row, index });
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
