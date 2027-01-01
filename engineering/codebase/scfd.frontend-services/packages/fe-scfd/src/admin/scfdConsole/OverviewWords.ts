import { type ContentSourceAttentionModel, ContentSourceAttentionType } from '../../contracts';
import { codeToWords } from '../../to-extract/foundation/formatters/Text';
import { RunsTexts } from './texts/runs/RunsTexts';
import { SchedulesTexts } from './texts/schedules/SchedulesTexts';
import { SourcesTexts } from './texts/sources/SourcesTexts';
import { outcomeWords } from './RunWords';

/** The Overview's lines that stand alone: the healthy attention line, the worker row and the load states. */
export const OverviewWords = SchedulesTexts.overview;

/** The Overview's Categories panel: its heading and the lines it shows in place of its tiles. */
export const CategoryWords = SchedulesTexts.categories;

/** The name a severity glyph reads to a screen reader. */
export const SeverityWords = SchedulesTexts.severity;

/** The link an attention row ends with: the tab that owns the problem. */
export const AttentionTabWords = SourcesTexts.page.tabs;

/** What an attention row's fact names: its stage and that stage's backlog, split into queued and failed items. */
export interface AttentionNames {
  readonly stage?: string;
  readonly pending?: number;
  readonly failed?: number;
}

/** One problem in one line, without its section: `Post Preview Capture failed · rate limited`. */
export function attentionFact(row: ContentSourceAttentionModel, names: AttentionNames = {}) {
  const { attention: words } = SchedulesTexts;
  const why = (fact: string) => (row.reasonType ? `${fact} · ${outcomeWords(row.reasonType)}` : fact);
  const count = row.count ?? 1;
  switch (row.type) {
    case ContentSourceAttentionType.StageFailed:
      return why(names.stage ? words.stageFailed(names.stage) : words.aStageFailed);
    case ContentSourceAttentionType.Backlog: {
      const failed = names.failed ?? 0;
      return [
        words.backlog(names.stage ?? RunsTexts.work.postFollowUpCapture),
        words.queued(names.pending ?? row.count ?? 0),
        ...(failed > 0 ? [words.failed(failed)] : []),
      ].join(' · ');
    }
    case ContentSourceAttentionType.ConsecutiveFailures:
      return SourcesTexts.header.failuresInRow(count);
    case ContentSourceAttentionType.HostPaused:
      return why(words.paused);
    case ContentSourceAttentionType.Refusal:
      return why(words.refused);
    case ContentSourceAttentionType.RunsNeedAttention:
      return words.runs(count);
    default:
      return codeToWords(String(row.type));
  }
}
