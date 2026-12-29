import { type ContentSourceAttentionModel, ContentSourceAttentionType } from '../../contracts';
import { codeToWords } from '../../to-extract/foundation/formatters/Text';
import { consoleTable, consoleTexts } from './ConsoleLanguage';
import { outcomeWords } from './RunWords';

/** The Overview's lines that stand alone: the healthy attention line, the worker row and the load states. */
export const OverviewWords = consoleTable((texts) => texts.schedules.overview);

/** The Overview's Categories panel: its heading and the lines it shows in place of its tiles. */
export const CategoryWords = consoleTable((texts) => texts.schedules.categories);

/** The name a severity glyph reads to a screen reader. */
export const SeverityWords = consoleTable((texts) => texts.schedules.severity);

/** The link an attention row ends with: the tab that owns the problem. */
export const AttentionTabWords = consoleTable((texts) => texts.sources.page.tabs);

/** What an attention row's fact names: its stage and that stage's backlog, split into queued and failed items. */
export interface AttentionNames {
  readonly stage?: string;
  readonly pending?: number;
  readonly failed?: number;
}

/** One problem in one line, without its section: `Post Preview Capture failed · rate limited`. */
export function attentionFact(row: ContentSourceAttentionModel, names: AttentionNames = {}) {
  const { attention: words } = consoleTexts().schedules;
  const why = (fact: string) => (row.reasonType ? `${fact} · ${outcomeWords(row.reasonType)}` : fact);
  const count = row.count ?? 1;
  switch (row.type) {
    case ContentSourceAttentionType.StageFailed:
      return why(names.stage ? words.stageFailed(names.stage) : words.aStageFailed);
    case ContentSourceAttentionType.Backlog: {
      const failed = names.failed ?? 0;
      return [
        words.backlog(names.stage ?? consoleTexts().runs.work.postFollowUpCapture),
        words.queued(names.pending ?? row.count ?? 0),
        ...(failed > 0 ? [words.failed(failed)] : []),
      ].join(' · ');
    }
    case ContentSourceAttentionType.ConsecutiveFailures:
      return consoleTexts().sources.header.failuresInRow(count);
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
