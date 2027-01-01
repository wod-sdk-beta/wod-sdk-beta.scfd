import { computed } from 'vue';
import { type ContentSourceOverviewModel, PipelineStatus, WorkType } from '../../contracts';
import { TooltipLineTone, type TooltipLine } from '../../to-extract/presentation/overlays/tooltipLines';
import { nextPostFollowUpCaptureWords, NextRunTiming, nextRunTiming } from './CollectionScheduleWords';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { contentSourceUnavailableReason } from './ContentSourcePresentation';
import { ContentSourceControlLabels } from './ContentSourceWords';
import { whenOf } from './DateWords';
import { WorkLabels } from './PipelineActivity';
import { isAutomaticSchedule, nextAutomaticSchedule } from './PipelineSchedule';
import { useScfdConsole } from './ScfdConsole';

/** When a source runs next, whether anything is scheduled at all, and the lines that tell of it. */
export function useContentSourceNextRun(source: () => ContentSourceOverviewModel, now: () => Date) {
  const session = useScfdConsole();
  /** Why this host cannot run the source; it replaces every word about a next or a current run. */
  const unavailableReason = computed(() => contentSourceUnavailableReason(source()));
  const pipelines = computed(() =>
    session.pipelines.value.filter((pipeline) => pipeline.contentSourceId === source().contentSourceId),
  );
  const stageSchedules = computed(() =>
    pipelines.value
      .filter((pipeline) => pipeline.status === PipelineStatus.Active)
      .flatMap((pipeline) => pipeline.schedules)
      .filter(
        ({ type: kind }) =>
          kind === WorkType.PostPreviewCapture ||
          kind === WorkType.PostFollowUpCapture ||
          kind === WorkType.PostContentProcessing,
      ),
  );
  const nextStage = computed(() => {
    const next = nextAutomaticSchedule(stageSchedules.value);
    const legacy = source().nextPostFollowUpCaptureAt;
    return next?.nextDueAtUtc && (!legacy || Date.parse(next.nextDueAtUtc) <= Date.parse(legacy)) ? next : undefined;
  });
  /** Whether this host lets the source run on a schedule. */
  const canRunOnSchedule = computed(() => !unavailableReason.value);
  const nextAt = computed(() =>
    canRunOnSchedule.value ? (nextStage.value?.nextDueAtUtc ?? source().nextPostFollowUpCaptureAt) : undefined,
  );
  /** Where the next run stands: scheduled, due, or late from 15 minutes past its time. */
  const timing = computed(() => nextRunTiming(nextAt.value, now()));
  /** The next run's time has passed; the words read `due · 4 min late`, the late minutes ticking. */
  const due = computed(() => timing.value !== NextRunTiming.Scheduled);
  const scheduled = computed(
    () => canRunOnSchedule.value && (!!nextAt.value || stageSchedules.value.some(isAutomaticSchedule)),
  );
  /** Nothing is scheduled: the idle run control reads "run now", with no clock. */
  const unscheduled = computed(() => !scheduled.value && !nextAt.value);
  const nextText = computed(() =>
    scheduled.value && !nextAt.value
      ? ContentSourceControlLabels.Scheduled
      : nextPostFollowUpCaptureWords(nextAt.value, now(), true),
  );
  /** The next run, one fact per line: which run, then when. */
  const nextHint = computed<TooltipLine[]>(() => {
    if (unavailableReason.value) return [{ text: unavailableReason.value }];
    const next = nextAt.value;
    const words = PipelinesTexts.nextRun;
    if (!next) return [{ text: scheduled.value ? words.automatic : words.none }];
    const label = nextStage.value ? words.stage(WorkLabels[nextStage.value.type]) : words.collection;
    return [
      { text: label },
      { text: whenOf(next, now()), ...(timing.value === NextRunTiming.Late ? { tone: TooltipLineTone.Warning } : {}) },
    ];
  });

  return {
    unavailableReason,
    pipelines,
    timing,
    due,
    unscheduled,
    text: nextText,
    hint: nextHint,
  };
}
