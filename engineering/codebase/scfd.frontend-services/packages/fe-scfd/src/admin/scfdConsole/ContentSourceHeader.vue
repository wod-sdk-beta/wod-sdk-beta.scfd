<script setup lang="ts">
import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { CircleAlert, Clock, ClockAlert, FastForward, Hourglass, Square } from 'lucide-vue-next';
import { Icon, type IconAdapter } from '@wod-sdk-beta/fe/foundation/icons';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import {
  type ContentSourceHealthModel,
  type ContentSourceOverviewModel,
  type ContentSourcePostFollowUpCaptureModel,
  RunStatus,
  PlatformInstanceType,
  ContentSourceOverviewState,
  WorkType,
  ContentSourceStatus,
} from '../../contracts';

import { activeRun, isActiveRun } from './ConsoleFormat';
import { isReadKnown } from './ConsoleRead';
import KnobButton from './KnobButton.vue';
import LastPostFollowUpCaptureIcon from './LastPostFollowUpCaptureIcon.vue';
import NewPostsBars from './NewPostsBars.vue';
import { WorkLabels } from './PipelineActivity';

import { isAutomaticSchedule, nextAutomaticSchedule } from './PipelineSchedule';

import PillIcon from './PillIcon.vue';
import ContentSourceAvatar from './ContentSourceAvatar.vue';
import {
  contentSourceLastCollection,
  contentSourceRunState,
  contentSourceStateLabel,
  contentSourceUnavailableReason,
  platformInstanceTypeLabel,
} from './ContentSourcePresentation';

import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';

import { contentSourceProfileSchema } from './ContentSourceProfileSchema';

import {
  ContentSourceControlLabels,
  ageOf,
  lastPostFollowUpCaptureNote,
  lastPostFollowUpCaptureTone,
  nextPostFollowUpCaptureWords,
  nextRunTiming,
  outcomeWords,
  plural,
  readMethodOf,
  statusWords,
  tipText,
  TipLineClass,
  webUrlOf,
  whenOf,
  type TipLine,
  TipTone,
  ReadMethod,
  NextRunTiming,
} from './ContentSourceWords';
import { Size, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { Glyph } from './PostGlyphs';

import { RunControlState } from './RunControlState';

import { RunPhase } from './RunPhase';

import { KnobSide } from './KnobSide';

import { KnobTone } from './KnobTone';

import { KnobTrackTone } from './KnobTrackTone';

/** The source page's header strip: avatar, name and state, the 7-day trend, the last collection and the run control. */
defineOptions({ name: 'ContentSourceHeader' });
const props = defineProps<{ source: ContentSourceOverviewModel }>();
const session = useScfdConsole();
const { pending, canOperate, can } = session;
const now = ref(new Date());
let timer: ReturnType<typeof setInterval> | undefined;
onMounted(() => {
  timer = setInterval(() => (now.value = new Date()), 15_000);
});
onUnmounted(() => clearInterval(timer));
/** The drawn size of ContentSourceAvatar's `md` tile (`size-10`); the trend's bars take it as their height. */
const AvatarSize = 40;
/** How long a refused stop stays red on its control. */
const FailureShownMs = 4000;
/** @internal The action name shared by the active collection control and its tooltip. */
const StopCollectingLabel = 'Stop the collection';
let stopFailedTimer: ReturnType<typeof setTimeout> | undefined;
onUnmounted(() => clearTimeout(stopFailedTimer));

const publisher = computed(() => session.publisherOf(props.source.contentPublisherId));
const publisherName = computed(() => publisher.value?.name ?? '');
/** A publisher carries no picture of its own: its brand is the stored favicon of a website among its sources. */
const brandFavicon = computed(() => {
  const contentPublisherId = props.source.contentPublisherId;
  if (!contentPublisherId) return undefined;
  return session.overviews.value.find(
    (item) =>
      item.contentPublisherId === contentPublisherId &&
      item.platformInstanceType === PlatformInstanceType.Other &&
      item.faviconUrl,
  )?.faviconUrl;
});
const weekTrend = computed(() => props.source.newPostsDaily.slice(-7));
const weekTotal = computed(() =>
  new Intl.NumberFormat('en-GB').format(weekTrend.value.reduce((sum, value) => sum + value, 0)),
);
/** Why this host cannot run the source; it replaces every word about a next or a current run. */
const unavailableReason = computed(() => contentSourceUnavailableReason(props.source));
const needsAttention = computed(
  () => contentSourceRunState(props.source) === ContentSourceOverviewState.NeedsAttention,
);
const method = computed(() => readMethodOf(props.source.platformInstanceType));
const openLabel = computed(() => (method.value === ReadMethod.Site ? 'Open the site' : 'Open source'));
const pipelines = computed(() =>
  session.pipelines.value.filter((pipeline) => pipeline.contentSourceId === props.source.contentSourceId),
);
const contentSourceState = computed(
  () => props.source.contentSourceStatus ?? session.contentSourceOf(props.source.contentSourceId)?.status,
);
const stateLabel = computed(() =>
  contentSourceStateLabel({
    ...props.source,
    ...(contentSourceState.value ? { contentSourceStatus: contentSourceState.value } : {}),
  }),
);
const readingActive = computed(() => contentSourceState.value !== ContentSourceStatus.Paused);
const site = computed(() => {
  const url = webUrlOf(props.source.url);
  return url && props.source.platformInstanceType === PlatformInstanceType.Other ? new URL('/', url).href : url;
});
/** The newest run, whatever its outcome; an unavailable source's unfinished one is left out. */
const last = computed(() => contentSourceLastCollection(props.source));
/** The last run while it has not ended: the header shows it live instead of the last successful run. */
const live = computed(() => (last.value && isActiveRun(last.value) ? last.value : undefined));
/** The newest completed or partial run: the knob's age, when the source last gave posts. */
const success = computed(() => props.source.lastSuccessfulPostFollowUpCapture);
const lastFailed = computed(
  () => last.value?.status === RunStatus.Failed || lastPostFollowUpCaptureTone(last.value) === InertPillVariant.Danger,
);
const lastText = computed(() => {
  if (live.value) return statusWords(live.value.status);
  return success.value ? ageOf(success.value.at, now.value, true) : ContentSourceControlLabels.NoCollectionYet;
});
/** An active run, one fact per line: what it is doing, then since when it waits or works. */
function liveHint({ status, at }: ContentSourcePostFollowUpCaptureModel): TipLine[] {
  if (status === RunStatus.Queued) return [{ text: 'Collection queued' }, { text: whenOf(at, now.value) }];
  const queued = { text: `queued ${whenOf(at, now.value)}` };
  return status === RunStatus.Paused
    ? [{ text: 'Collection paused' }, { text: 'It resumes when the provider allows more reads' }, queued]
    : [{ text: 'Collecting now' }, queued];
}
/** The runs, one fact per line: the run in flight, else the last successful one, then a latest run that failed. */
const lastHint = computed<TipLine[]>(() => {
  if (live.value) return liveHint(live.value);
  const collection = last.value;
  const good = success.value;
  const lines: TipLine[] = good
    ? [{ text: 'Last successful collection' }, { text: `${whenOf(good.at, now.value)} · ${good.newPosts} new` }]
    : [{ text: ContentSourceControlLabels.NoCollectionYet }];
  if (collection && collection.status !== RunStatus.Completed && collection.status !== RunStatus.Partial)
    lines.push({
      text: [`Latest run ${whenOf(collection.at, now.value)}`, lastPostFollowUpCaptureNote(collection)]
        .filter(Boolean)
        .join(' · '),
      tone: collection.status === RunStatus.Failed ? TipTone.Danger : TipTone.Warning,
    });
  return lines;
});
/** What holds the source back, one fact per line; empty while it reads normally, so its state line has no tooltip. */
const healthTip = computed<TipLine[]>(() => {
  if (unavailableReason.value) return [{ text: unavailableReason.value }];
  // An overview from a server that predates the health block carries none.
  const health: Partial<ContentSourceHealthModel> = props.source.health ?? {};
  const { pausedUntil, pauseReasonType: pauseReason, lastRefusal, consecutiveFailures = 0 } = health;
  const paused = !!pausedUntil && Date.parse(pausedUntil) > now.value.getTime();
  const successAt = props.source.lastSuccessfulPostFollowUpCapture?.at;
  const refused =
    !!lastRefusal &&
    Number.isFinite(Date.parse(lastRefusal.at)) &&
    !(Date.parse(successAt ?? '') >= Date.parse(lastRefusal.at));
  if (!paused && !refused) return [];
  const lines: TipLine[] = [];
  if (paused)
    lines.push({
      text: [`Reading paused until ${whenOf(pausedUntil, now.value)}`, pauseReason && outcomeWords(pauseReason)]
        .filter(Boolean)
        .join(' · '),
      tone: TipTone.Warning,
    });
  if (refused)
    lines.push({
      text: [`The site refused a read ${whenOf(lastRefusal.at, now.value)}`, outcomeWords(lastRefusal.outcomeType)]
        .filter(Boolean)
        .join(' · '),
      tone: TipTone.Danger,
    });
  if (consecutiveFailures > 0) lines.push({ text: `${plural(consecutiveFailures, 'failure')} in a row` });
  return lines;
});
const stageSchedules = computed(() =>
  pipelines.value
    .filter((pipeline) => pipeline.status === ContentSourceStatus.Active)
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
  const legacy = props.source.nextPostFollowUpCaptureAt;
  return next?.nextDueAtUtc && (!legacy || Date.parse(next.nextDueAtUtc) <= Date.parse(legacy)) ? next : undefined;
});
/** Whether the source's own switch and this host let it run on a schedule. */
const canRunOnSchedule = computed(() => readingActive.value && !unavailableReason.value);
const nextAt = computed(() =>
  canRunOnSchedule.value ? (nextStage.value?.nextDueAtUtc ?? props.source.nextPostFollowUpCaptureAt) : undefined,
);
/** Where the next run stands: scheduled, due, or late from 15 minutes past its time. */
const timing = computed(() => nextRunTiming(nextAt.value, now.value));
/** The next run's time has passed; the words read `due · 4 min late`, the late minutes ticking. */
const due = computed(() => timing.value !== NextRunTiming.Scheduled);
/** The idle run control's clock and words colour by the timing; `scheduled` keeps the track's muted text. */
const TimingLook: Record<NextRunTiming, { icon: IconAdapter; tone?: string }> = {
  scheduled: { icon: Clock },
  due: { icon: Hourglass, tone: 'text-info' },
  late: { icon: ClockAlert, tone: TipLineClass.warning },
};
const timingLook = computed(() => TimingLook[timing.value]);
const scheduled = computed(
  () => canRunOnSchedule.value && (!!nextAt.value || stageSchedules.value.some(isAutomaticSchedule)),
);
/** Nothing is scheduled: the idle run control reads "run now", with no clock. */
const unscheduled = computed(() => !scheduled.value && !nextAt.value);
const nextText = computed(() =>
  scheduled.value && !nextAt.value
    ? ContentSourceControlLabels.Scheduled
    : nextPostFollowUpCaptureWords(nextAt.value, now.value, true),
);
/** The next run, one fact per line: which run, then when. */
const nextHint = computed<TipLine[]>(() => {
  if (unavailableReason.value) return [{ text: unavailableReason.value }];
  if (!readingActive.value) return [{ text: 'Automatic runs are off. Each section’s schedule is preserved.' }];
  const next = nextAt.value;
  if (!next) return [{ text: scheduled.value ? 'Automatic runs enabled' : 'No runs scheduled' }];
  const label = nextStage.value ? `Next ${WorkLabels[nextStage.value.type].toLowerCase()} run` : 'Next collection';
  return [
    { text: label },
    { text: whenOf(next, now.value), ...(timing.value === NextRunTiming.Late ? { tone: TipTone.Warning } : {}) },
  ];
});
const fixedPublisher = computed(
  () =>
    contentSourceProfileSchema(session.capabilities.value[props.source.contentSourceId]?.configuration.scopeSchema)
      ?.fixedUrl,
);
const canCollect = computed(
  () =>
    canOperate.value &&
    can('pipelines:run') &&
    props.source.platformInstanceType !== PlatformInstanceType.Instagram &&
    !fixedPublisher.value,
);
const collectReason = computed(() => {
  if (unavailableReason.value) return unavailableReason.value;
  if (!readingActive.value) return 'This source is off. Section choices are preserved.';
  if (contentSourceState.value && contentSourceState.value !== ContentSourceStatus.Active)
    return 'This source is currently unavailable for collecting.';
  if (!pipelines.value.length) {
    if (session.pipelineState.value === ReadState.Loading) return 'Loading the sections…';
    return isReadKnown(session.pipelineState.value)
      ? 'Configure a section in Settings before collecting.'
      : 'The sections could not be loaded.';
  }
  if (!pipelines.value.some((pipeline) => pipeline.status !== ContentSourceStatus.Paused))
    return 'Enable a section to run a collection.';
  if (
    !props.source.sections.some(
      (section) => !section.isPaused && (section.postFollowUpCaptureType || section.isCollecting),
    )
  )
    return 'Configure a collection action for a section before running it.';
  return '';
});

/** The source's active run: a loaded one, else its last collection. */
const current = computed(() => {
  const ids = new Set(pipelines.value.map((pipeline) => pipeline.id));
  const loaded = session.runs.value.filter((run) => ids.has(run.pipelineId));
  // The stored run, so a run an unavailable source left queued can still be stopped.
  const collection = props.source.lastPostFollowUpCapture;
  const stored = collection && !session.runs.value.some((run) => run.id === collection.runId) ? [collection] : [];
  return activeRun<{ readonly status: RunStatus }>([...loaded, ...stored]);
});
const running = computed(() => current.value !== undefined);
/** The last collection's words colour: red after a failed latest run, else warning once the next run is late. */
const readingTone = computed(() => {
  if (lastFailed.value) return TipLineClass.danger;
  return timing.value === NextRunTiming.Late && success.value && !live.value ? TipLineClass.warning : undefined;
});
const runWords = computed(() => statusWords(current.value?.status ?? RunStatus.Running));
/** What a press of the run control is doing; the runs themselves come from the session's data. */
const phase = ref<RunPhase>(RunPhase.Idle);
/** The server's reason for the last refused start; empty when it gave none. */
const refusal = ref('');
watch(
  () => props.source.contentSourceId,
  () => {
    phase.value = RunPhase.Idle;
  },
);
watch(running, (active) => {
  if ((active && phase.value === RunPhase.Failed) || (!active && phase.value === RunPhase.Stopping))
    phase.value = RunPhase.Idle;
  if (!active && phase.value === RunPhase.StopFailed) phase.value = RunPhase.Idle;
});
/** A stop the server refused while the runs still go on. */
const stopFailed = computed(() => phase.value === RunPhase.StopFailed && running.value);
const runState = computed<RunControlState>(() => {
  if (phase.value === RunPhase.Starting) return RunControlState.Starting;
  if (phase.value === RunPhase.Stopping) return RunControlState.Stopping;
  if (stopFailed.value) return RunControlState.Failed;
  if (running.value) return RunControlState.Running;
  if (collectReason.value) return RunControlState.Disabled;
  if (phase.value === RunPhase.Failed) return RunControlState.Failed;
  return due.value ? RunControlState.Due : RunControlState.Scheduled;
});
const runActive = computed(
  () => runState.value === RunControlState.Running || runState.value === RunControlState.Stopping || stopFailed.value,
);
/** The source's own switch is off; unavailability is said first, as its reason. */
const runOff = computed(
  () => runState.value === RunControlState.Disabled && !readingActive.value && !unavailableReason.value,
);
const runWhy = computed(() =>
  canCollect.value && runState.value === RunControlState.Disabled ? collectReason.value : '',
);
/** The idle run switch can be pressed: its knob is the lit button that starts a collection. */
const runPressable = computed(() => canCollect.value && !runWhy.value && !runOff.value);
const runLook = computed(() => {
  if (stopFailed.value) return { side: KnobSide.End, tone: KnobTrackTone.Danger, knob: KnobTone.Danger } as const;
  if (runActive.value) return { side: KnobSide.End, tone: KnobTrackTone.On, knob: KnobTone.Stop } as const;
  if (runState.value === RunControlState.Failed)
    return { side: KnobSide.Start, tone: KnobTrackTone.Danger, knob: KnobTone.Danger } as const;
  if (runPressable.value) return { side: KnobSide.Start, tone: KnobTrackTone.Off, knob: KnobTone.Solid } as const;
  return { side: KnobSide.Start, tone: KnobTrackTone.Off, knob: KnobTone.Off } as const;
});
const runAttrs = computed(() => ({
  'aria-label': canCollect.value ? (runActive.value ? StopCollectingLabel : 'Collect now') : undefined,
  'data-source-run': '',
  'data-state': runState.value,
}));
const runTip = computed<TipLine[]>(() => {
  if (stopFailed.value && canCollect.value) return [{ text: 'The collection could not stop. Press to try again.' }];
  if (runActive.value) return canCollect.value ? [{ text: StopCollectingLabel }] : lastHint.value;
  if (!canCollect.value) return nextHint.value;
  if (runWhy.value) return [{ text: runWhy.value }];
  if (runState.value === RunControlState.Failed)
    return refusal.value
      ? [{ text: refusal.value, tone: TipTone.Danger }, { text: 'Press to try again.' }]
      : [{ text: 'The collection could not start. Press to try again.' }];
  return [...nextHint.value, { text: 'Run the configured collection now', tone: TipTone.Muted }];
});

/** The last collection's tooltip, one fact per line: the runs while the source is on, else `source off`. */
const readingTip = computed<TipLine[]>(() =>
  readingActive.value ? lastHint.value : [{ text: ContentSourceControlLabels.SourceOff }],
);

async function startCollecting() {
  phase.value = RunPhase.Starting;
  refusal.value = '';
  let isUnanswered = false;
  const started = await session.collectNow(props.source.contentSourceId, {
    quiet: true,
    onFailure: (reason) => (refusal.value = reason),
    onUnanswered: () => (isUnanswered = true),
  });
  // An unanswered start may be queued, so the control claims no failure; the console's notice says it is unknown.
  if (phase.value === RunPhase.Starting) phase.value = started || isUnanswered ? RunPhase.Idle : RunPhase.Failed;
}

async function stopCollecting() {
  clearTimeout(stopFailedTimer);
  phase.value = RunPhase.Stopping;
  let isUnanswered = false;
  const stopped = await session.stopContentSourceRuns(props.source.contentSourceId, {
    quiet: true,
    onUnanswered: () => (isUnanswered = true),
  });
  if (phase.value !== RunPhase.Stopping) return;
  if (stopped && running.value) return;
  if (stopped || isUnanswered || !running.value) {
    phase.value = RunPhase.Idle;
    return;
  }
  phase.value = RunPhase.StopFailed;
  stopFailedTimer = setTimeout(() => {
    if (phase.value === RunPhase.StopFailed) phase.value = RunPhase.Idle;
  }, FailureShownMs);
}

/** What the live region announces: a refused start, with the server's reason, or a refused stop. */
const announcement = computed(() => {
  if (stopFailed.value) return "Couldn't stop the collection";
  if (runState.value !== RunControlState.Failed) return '';
  return ["Couldn't start the collection", refusal.value].filter(Boolean).join('. ');
});

function pressRun() {
  if (!canCollect.value || pending.value || runState.value === RunControlState.Disabled) return;
  if (runState.value === RunControlState.Running || stopFailed.value) void stopCollecting();
  else if (runState.value !== RunControlState.Starting && runState.value !== RunControlState.Stopping)
    void startCollecting();
}
</script>

<template>
  <header class="@container/source rounded-2xl border border-border bg-card" aria-label="Source">
    <div
      class="grid min-w-0 grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 gap-y-2 p-4 @max-[20rem]/source:p-3 @min-[30rem]/source:p-6 @min-[34rem]/source:py-4 @min-[34rem]/source:grid-cols-[minmax(0,auto)_minmax(0,1fr)_auto] @min-[34rem]/source:gap-x-8 @min-[48rem]/source:grid-cols-[minmax(0,auto)_auto_minmax(0,1fr)_auto] @min-[48rem]/source:gap-x-4"
    >
      <div class="col-start-1 row-start-1 flex min-w-0 items-center gap-3">
        <Tooltip v-if="site" :content="openLabel" :open-delay="200">
          <a
            :href="site"
            target="_blank"
            rel="noopener noreferrer"
            :aria-label="openLabel"
            class="group/avatar relative inline-flex shrink-0 rounded-xl after:absolute after:-inset-1 after:content-['']"
            :class="FocusRing.Default"
            v-bind="{ 'data-source-home': '' }"
          >
            <ContentSourceAvatar
              :platform-instance-type="props.source.platformInstanceType"
              :favicon-url="props.source.faviconUrl"
              :brand-favicon-url="brandFavicon"
              :name="publisherName || props.source.name"
              :size="Size.Md"
            >
              <span
                class="absolute inset-0 flex items-center justify-center bg-primary/80 text-primary-foreground opacity-0 transition-opacity group-hover/avatar:opacity-100 group-focus-visible/avatar:opacity-100"
                v-bind="{ 'data-source-home-overlay': '' }"
              >
                <PillIcon :name="Glyph.External" :size="16" />
              </span>
            </ContentSourceAvatar>
          </a>
        </Tooltip>
        <ContentSourceAvatar
          v-else
          :platform-instance-type="props.source.platformInstanceType"
          :favicon-url="props.source.faviconUrl"
          :brand-favicon-url="brandFavicon"
          :name="publisherName || props.source.name"
          :size="Size.Md"
        />
        <div class="flex min-w-0 flex-1 flex-col">
          <h1 class="truncate text-lg leading-6 font-semibold tracking-tight" :title="props.source.name">
            {{ props.source.name }}
          </h1>
          <Tooltip :content="tipText(healthTip)" :is-disabled="!healthTip.length" :open-delay="200">
            <template #content>
              <span
                v-for="(line, index) in healthTip"
                :key="index"
                class="block"
                :class="line.tone && TipLineClass[line.tone]"
              >
                {{ line.text }}
              </span>
            </template>
            <p
              class="truncate text-xs font-medium"
              :class="[needsAttention ? 'text-warning-soft-foreground' : 'text-muted-foreground', FocusRing.Default]"
              v-bind="{
                'data-source-state': '',
                'data-source-health': healthTip.length ? '' : undefined,
                tabindex: healthTip.length ? 0 : undefined,
              }"
            >
              <span class="sr-only">{{ platformInstanceTypeLabel(props.source.platformInstanceType) }} ·</span>
              {{ stateLabel }}
            </p>
          </Tooltip>
        </div>
      </div>
      <div
        v-if="weekTrend.length"
        class="col-start-1 row-start-2 flex shrink-0 items-center gap-2 self-end justify-self-start @max-[14rem]/source:hidden @min-[34rem]/source:col-start-2 @min-[34rem]/source:row-start-1 @min-[34rem]/source:self-center @min-[48rem]/source:col-start-2 @min-[48rem]/source:row-start-1 @min-[48rem]/source:ms-4 @min-[48rem]/source:self-center"
        v-bind="{ 'data-source-trend': '' }"
      >
        <NewPostsBars :values="weekTrend" :height="AvatarSize" />
        <span class="flex flex-col whitespace-nowrap" aria-hidden="true" v-bind="{ 'data-source-trend-label': '' }">
          <span class="text-sm font-semibold tabular-nums">{{ weekTotal }}</span>
          <span class="text-xs text-muted-foreground">last 7 days</span>
        </span>
      </div>
      <div
        class="col-start-2 row-start-1 row-span-2 flex min-w-[148px] flex-col items-stretch gap-2 @max-[20rem]/source:min-w-[120px] @min-[34rem]/source:col-start-3 @min-[34rem]/source:row-start-1 @min-[34rem]/source:row-span-1 @min-[48rem]/source:col-start-4 @min-[48rem]/source:row-span-1 @min-[48rem]/source:row-start-1 @min-[48rem]/source:min-w-0 @min-[48rem]/source:flex-row"
        v-bind="{ 'data-source-strip': '' }"
      >
        <Tooltip :content="tipText(readingTip)" :open-delay="200">
          <template #content>
            <span
              v-for="(line, index) in readingTip"
              :key="index"
              class="block"
              :class="line.tone && TipLineClass[line.tone]"
            >
              {{ line.text }}
            </span>
          </template>
          <p
            class="flex h-[42px] min-w-0 items-center justify-center gap-1.5 rounded-full px-3 text-xs font-semibold whitespace-nowrap @min-[48rem]/source:w-40"
            :class="[readingTone ?? 'text-muted-foreground', FocusRing.Default]"
            tabindex="0"
            v-bind="{ 'data-source-reading': '' }"
          >
            <template v-if="readingActive">
              <LastPostFollowUpCaptureIcon v-if="live || success" :status="live?.status" />
              <span class="min-w-0 truncate" :title="lastText">
                <span v-if="success && !live" class="sr-only">
                  {{ ContentSourceControlLabels.LastSuccessfulCollection }}
                </span>
                {{ lastText }}
              </span>
            </template>
            <span v-else class="min-w-0 truncate" :title="ContentSourceControlLabels.SourceOff">
              {{ ContentSourceControlLabels.SourceOff }}
            </span>
          </p>
        </Tooltip>
        <Tooltip :content="tipText(runTip)" :open-delay="200">
          <template #content>
            <span
              v-for="(line, index) in runTip"
              :key="index"
              class="block"
              :class="line.tone && TipLineClass[line.tone]"
            >
              {{ line.text }}
            </span>
          </template>
          <span
            :tabindex="runWhy ? 0 : undefined"
            :aria-label="runWhy || undefined"
            class="flex min-w-0 rounded-full @min-[48rem]/source:w-40"
            :class="FocusRing.Default"
          >
            <KnobButton
              :knob-side="runLook.side"
              :tone="runLook.tone"
              :knob-tone="runLook.knob"
              :is-disabled="!!runWhy || runOff"
              :is-loading="runState === RunControlState.Starting || runState === RunControlState.Stopping"
              :readonly="!canCollect"
              v-bind="runAttrs"
              @click="pressRun"
            >
              <template #knob>
                <Icon v-if="runState === RunControlState.Failed" :icon="CircleAlert" :size="16" />
                <Icon v-else-if="runActive" :icon="Square" :size="12" fill="currentColor" />
                <Icon v-else :icon="FastForward" :size="16" fill="currentColor" />
              </template>
              <span v-if="stopFailed" class="min-w-0 truncate" :title="ContentSourceControlLabels.StopFailed">
                {{ ContentSourceControlLabels.StopFailed }}
              </span>
              <span v-else-if="runActive" class="min-w-0 truncate" :title="runWords">{{ runWords }}</span>
              <span
                v-else-if="runState === RunControlState.Failed"
                class="min-w-0 truncate"
                :title="ContentSourceControlLabels.StartFailed"
              >
                {{ ContentSourceControlLabels.StartFailed }}
              </span>
              <span v-else-if="runOff" class="min-w-0 truncate" :title="ContentSourceControlLabels.Off">
                {{ ContentSourceControlLabels.Off }}
              </span>
              <span v-else-if="unscheduled" class="min-w-0 truncate" :title="ContentSourceControlLabels.RunNow">
                {{ ContentSourceControlLabels.RunNow }}
              </span>
              <template v-else>
                <Icon :icon="timingLook.icon" :size="14" class="shrink-0" :class="timingLook.tone" />
                <span
                  class="min-w-0 truncate"
                  :class="timingLook.tone"
                  :title="nextText"
                  v-bind="{ 'data-timing': timing }"
                >
                  <span class="sr-only">{{ ContentSourceControlLabels.NextScheduledRun }}</span>
                  {{ nextText }}
                </span>
              </template>
            </KnobButton>
          </span>
        </Tooltip>
        <span class="sr-only" role="status" aria-live="polite">
          {{ announcement }}
        </span>
      </div>
    </div>
  </header>
</template>
