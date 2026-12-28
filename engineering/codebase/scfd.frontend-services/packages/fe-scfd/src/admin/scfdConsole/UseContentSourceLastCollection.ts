import { computed } from 'vue';
import {
  type ContentSourceOverviewModel,
  type ContentSourcePostFollowUpCaptureModel,
  RunStatus,
} from '../../contracts';
import { TooltipLineTone, type TooltipLine } from '../../to-extract/presentation/overlays/tooltipLines';
import { isActiveRun } from './ConsoleFormat';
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
    if (status === RunStatus.Queued) return [{ text: 'Collection queued' }, { text: whenOf(at, now()) }];
    const queued = { text: `queued ${whenOf(at, now())}` };
    return status === RunStatus.Paused
      ? [{ text: 'Collection paused' }, { text: 'It resumes when the provider allows more reads' }, queued]
      : [{ text: 'Collecting now' }, queued];
  }
  /** The runs, one fact per line: the run in flight, else the last successful one, then a latest run that failed. */
  const lastHint = computed<TooltipLine[]>(() => {
    if (live.value) return liveHint(live.value);
    const collection = last.value;
    const good = success.value;
    const lines: TooltipLine[] = good
      ? [{ text: 'Last successful collection' }, { text: `${whenOf(good.at, now())} · ${good.newPosts} new` }]
      : [{ text: ContentSourceControlLabels.NoCollectionYet }];
    if (collection && collection.status !== RunStatus.Completed && collection.status !== RunStatus.Partial)
      lines.push({
        text: [`Latest run ${whenOf(collection.at, now())}`, lastPostFollowUpCaptureNote(collection)]
          .filter(Boolean)
          .join(' · '),
        tone: collection.status === RunStatus.Failed ? TooltipLineTone.Danger : TooltipLineTone.Warning,
      });
    return lines;
  });

  return { last, live, success, hint: lastHint };
}
