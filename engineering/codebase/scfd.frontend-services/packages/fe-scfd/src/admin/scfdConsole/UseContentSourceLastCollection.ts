import { computed } from 'vue';
import {
  type ContentSourceOverviewModel,
  type ContentSourcePostFollowUpCaptureModel,
  RunStatus,
} from '../../contracts';
import { TooltipLineTone, type TooltipLine } from '../../to-extract/presentation/overlays/tooltipLines';
import { isActiveRun } from './ConsoleFormat';
import { consoleTexts } from './ConsoleLanguage';
import { contentSourceLastCollection } from './ContentSourcePresentation';
import { ContentSourceControlLabels } from './ContentSourceWords';
import { whenOf } from './DateWords';
import { lastPostFollowUpCaptureNote } from './RunWords';

/** A source's newest run and newest successful one, with the lines that tell of them. */
export function useContentSourceLastCollection(source: () => ContentSourceOverviewModel, now: () => Date) {
  /** The newest run, whatever its outcome; an unavailable source's unfinished one is left out. */
  const last = computed(() => contentSourceLastCollection(source()));
  /** The last run while it has not ended: the header shows it live instead of the last successful run. */
  const live = computed(() => (last.value && isActiveRun(last.value) ? last.value : undefined));
  /** The newest completed or partial run: the knob's age, when the source last gave posts. */
  const success = computed(() => source().lastSuccessfulPostFollowUpCapture);
  /** An active run, one fact per line: what it is doing, then since when it waits or works. */
  function liveHint({ status, at }: ContentSourcePostFollowUpCaptureModel): TooltipLine[] {
    const words = consoleTexts().runs.lastCollection;
    if (status === RunStatus.Queued) return [{ text: words.queued }, { text: whenOf(at, now()) }];
    const queued = { text: words.queuedAt(whenOf(at, now())) };
    return status === RunStatus.Paused
      ? [{ text: words.paused }, { text: words.resumes }, queued]
      : [{ text: words.collecting }, queued];
  }
  /** The runs, one fact per line: the run in flight, else the last successful one, then a latest run that failed. */
  const lastHint = computed<TooltipLine[]>(() => {
    if (live.value) return liveHint(live.value);
    const collection = last.value;
    const good = success.value;
    const { lastCollection: words, counts } = consoleTexts().runs;
    const lines: TooltipLine[] = good
      ? [{ text: words.successful }, { text: `${whenOf(good.at, now())} · ${counts.added(good.newPosts)}` }]
      : [{ text: ContentSourceControlLabels.NoCollectionYet }];
    if (collection && collection.status !== RunStatus.Completed && collection.status !== RunStatus.Partial)
      lines.push({
        text: [words.latestRun(whenOf(collection.at, now())), lastPostFollowUpCaptureNote(collection)]
          .filter(Boolean)
          .join(' · '),
        tone: collection.status === RunStatus.Failed ? TooltipLineTone.Danger : TooltipLineTone.Warning,
      });
    return lines;
  });

  return { last, live, success, hint: lastHint };
}
