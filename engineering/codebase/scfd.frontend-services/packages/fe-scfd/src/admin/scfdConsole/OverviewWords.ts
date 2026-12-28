import { type ContentSourceAttentionModel, ContentSourceAttentionType } from '../../contracts';
import { codeToWords } from '../../to-extract/foundation/formatters/Text';
import { plural } from './ContentSourceWords';
import { outcomeWords } from './RunWords';

/** The Overview's lines that stand alone: the healthy attention line, the worker row and the load states. */
export const OverviewWords = {
  NothingNeedsAttention: 'Nothing needs attention',
  WorkerOff: 'The SCFD worker is off on this server · queued runs wait',
  /** The accessible name of the attention rows about the whole source, which carry no heading. */
  WholeContentSource: 'Whole source',
  Checking: 'Checking what needs you…',
  Activity: 'Activity',
  LoadingActivity: 'Loading activity…',
  FewerNewPosts: 'Fewer new posts',
  MoreNewPosts: 'More',
  FailedRun: 'A run failed',
} as const;

/** The Overview's Categories panel: its heading and the lines it shows in place of its tiles. */
export const CategoryWords = {
  Heading: 'Categories',
  Reading: 'Reading this source’s categories…',
  None: 'This source lists no categories.',
} as const;

/** The name a severity glyph reads to a screen reader. */
export const SeverityWords = { danger: 'Problem', warning: 'Warning' } as const;

/** The link an attention row ends with: the tab that owns the problem. */
export const AttentionTabWords = { pipelines: 'Pipelines', runs: 'Runs', settings: 'Settings' } as const;

/** What an attention row's fact names: its stage and that stage's backlog, split into queued and failed items. */
export interface AttentionNames {
  readonly stage?: string;
  readonly pending?: number;
  readonly failed?: number;
}

/** One problem in one line, without its section: `Post Preview Capture failed · rate limited`. */
export function attentionFact(row: ContentSourceAttentionModel, names: AttentionNames = {}) {
  const stage = names.stage ?? 'A stage';
  const why = (reason?: string) => (reason ? ` · ${reason}` : '');
  const count = row.count ?? 1;
  switch (row.type) {
    case ContentSourceAttentionType.StageFailed:
      return `${stage} failed${why(row.reasonType && outcomeWords(row.reasonType))}`;
    case ContentSourceAttentionType.Backlog: {
      const failed = names.failed ?? 0;
      return `${names.stage ?? 'Post FollowUp Capture'} backlog · ${names.pending ?? row.count ?? 0} queued${failed > 0 ? ` · ${failed} failed` : ''}`;
    }
    case ContentSourceAttentionType.ConsecutiveFailures:
      return `${plural(count, 'failure')} in a row`;
    case ContentSourceAttentionType.HostPaused:
      return `Reading is paused${why(row.reasonType && outcomeWords(row.reasonType))}`;
    case ContentSourceAttentionType.Refusal:
      return `The site refused a read${why(row.reasonType && outcomeWords(row.reasonType))}`;
    case ContentSourceAttentionType.RunsNeedAttention:
      return `${plural(count, 'run')} ${count === 1 ? 'needs' : 'need'} attention`;
    default:
      return codeToWords(String(row.type));
  }
}
