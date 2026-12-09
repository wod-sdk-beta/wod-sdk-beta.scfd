<script setup lang="ts">
import { InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { CircleAlert, Clock, ClockAlert, FastForward, Hourglass, Plug, Square } from 'lucide-vue-next';
import { Icon, type IconAdapter } from '@wow-two-beta/fe/foundation/icons';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import {
  type PostSourceHealthModel,
  type PostSourceOverviewModel,
  RunStatus,
  PostSourceFamily,
  PostSourceOverviewState,
  PostSourcePermission,
  WorkType,
  PostSourceStatus,
  RunTriggerType,
} from '../../contracts';

import KnobButton from './KnobButton.vue';
import LastPostFollowUpCaptureIcon from './LastPostFollowUpCaptureIcon.vue';
import NewPostsBars from './NewPostsBars.vue';
import { WorkLabels } from './PipelineActivity';

import { isAutomaticSchedule, nextAutomaticSchedule } from './PipelineSchedule';

import PillIcon from './PillIcon.vue';
import SlashedPlugIcon from './SlashedPlugIcon.vue';
import PostSourceAvatar from './PostSourceAvatar.vue';
import { postSourcePauseReason, postSourceStateLabel, postSourceTypeLabel } from './PostSourcePresentation';

import { useScfdConsole } from './ScfdConsole';

import { postSourceProfileSchema } from './PostSourceProfileSchema';

import {
  PostSourceControlLabels,
  ageOf,
  lastPostFollowUpCaptureNote,
  lastPostFollowUpCaptureTone,
  nextPostFollowUpCaptureWords,
  nextRunTiming,
  outcomeWords,
  plural,
  readMethodOf,
  siteUrlOf,
  tipText,
  TipLineClass,
  webUrlOf,
  whenOf,
  type TipLine,
  TipTone,
  ReadMethod,
  NextRunTiming,
} from './PostSourceWords';
import { Size, FocusRing } from '@wow-two-beta/fe/foundation/styles';
import { Glyph } from './PostGlyphs';

import { ReadingControlState } from './ReadingControlState';

import { RunControlState } from './RunControlState';

import { RunPhase } from './RunPhase';

import { KnobSide } from './KnobSide';

import { KnobTone } from './KnobTone';

import { KnobTrackTone } from './KnobTrackTone';

/**
 * Names the source above its tabs in one compact strip at every width: a 40px brand avatar — a website's own favicon,
 * else that of a website of the same publisher, else the initial of the publisher's name, with no badge — the name trimmed to
 * one line (its title holds the full name) with the state as words under it, the 7-day trend, and two toggle-shaped
 * controls, each a pill with a round knob that slides, its words on the side the knob is not on, explained by a tooltip.
 *
 * The reading switch shows the action on its knob. On, the slashed plug at the end lets the user pause reading. The
 * words show a run in flight ("running", "queued"), else the age of the last successful — completed or partial — run
 * ("3 h"), red if the latest run failed, or "on" before the first success; the tooltip adds the latest run when it did
 * not succeed. Off, the plain plug
 * at the start lets the user resume reading. While a run-now collection of the source — a run queued by hand, or one whose server names no trigger —
 * is queued or running, or while the run control starts or stops one, it is disabled: stop that run before pausing. A
 * scheduled run does not hold it: pausing is allowed, and the run control keeps showing that run, its stop knob live,
 * until the run ends or is stopped. A change the server refuses keeps the switch where it was and turns it red for 4 seconds, an alert on its knob, announced.
 *
 * The run control runs a collection — one per collected section. Idle, its knob sits at the start with a fast-forward
 * icon by the next run's words, or by "run now" with no clock when nothing is scheduled. The knob is filled when that run is due, and its words read "due", then "due · 4 min late" from a minute late on.
 * The words and their icon show the timing (`nextRunTiming`): muted by a clock while scheduled, info by an hourglass once
 * due, warning by an alert clock from 15 minutes late on, when the reading switch's age and the tooltip's time turn
 * warning too; red stays for failures. It spins while the collection starts, then moves
 * to the end with a stop square by "running" ("queued" while every run waits); a press there stops every run of the
 * source and the knob slides back. A start the server refuses turns the control red, "couldn't start", announced; the
 * next press tries again. A stop the server refuses keeps the knob at the end, red with an alert, "couldn't stop",
 * announced, for 4 seconds. Neither control sends a notice of its own: the outcome shows on the control, and only a
 * started run that later fails is reported by the session. A paused source shows "off" and a dimmed knob in both
 * controls — the plain plug on the switch, the fast-forward on the run control — and disables the run control unless
 * a run still goes on. Without permission to change or run the source, each control still shows
 * the last or next run.
 *
 * Its inset is even on all four sides: 16px, 12px below a 20rem width and 24px from a 30rem width, except from
 * 34rem up — the one-row band (tablets) and the desktop strip — which keeps 24px left and right but 16px top and bottom. The avatar links to the source's home page and, on hover or keyboard
 * focus, shows an open-external icon over a tinted tile. Touch: the tile stays hidden, since a tap on the avatar
 * opens the page at once; the avatar reaches 48px through its own `after:-inset-1`. There is no type or publisher pill and no type watermark: the
 * breadcrumb shows the type's icon and names the publisher, and screen readers get the type from the state line. It lays
 * itself out by its own width (`@container/source`), so a split pane narrows it the way a phone does: below 34rem the
 * identity sits top-left with the trend under it and the two controls stack in a right column, equal in width, at
 * least 148px (120px below 20rem, where a control's words trim to one line with the full words in their title); from
 * 34rem everything sits on one row with no second row: identity, the trend 32px after it, free space, then the two
 * controls still stacked at the end; from 48rem the row keeps identity, the trend 32px after it and free space, and
 * the two controls sit side by side at the end. The
 * trend is the last 7 days of new posts as bars (tap or hover reads a day) with the 7-day total over "last 7 days"
 * beside them, centred against the bars the way the name and state sit beside the avatar; it hides below 14rem. The
 * bars are as tall as the avatar (40px), so the tallest spans its height and, sharing a row, their baseline is level
 * with its bottom.
 */
defineOptions({ name: 'PostSourceHeader' });
const props = defineProps<{ source: PostSourceOverviewModel }>();
const session = useScfdConsole();
const { pending, canOperate, can } = session;
const now = ref(new Date());
let timer: ReturnType<typeof setInterval> | undefined;
onMounted(() => {
  timer = setInterval(() => (now.value = new Date()), 15_000);
});
onUnmounted(() => clearInterval(timer));
/** The drawn size of PostSourceAvatar's `md` tile (`size-10`); the trend's bars take it as their height. */
const AvatarSize = 40;
const PostSourcePlugIconSize = 20;
/** How long a refused change or stop stays red on its control. */
const FailureShownMs = 4000;
/** @internal The action name shared by the active collection control and its tooltip. */
const StopCollectingLabel = 'Stop the collection';
let readingFailedTimer: ReturnType<typeof setTimeout> | undefined;
let stopFailedTimer: ReturnType<typeof setTimeout> | undefined;
onUnmounted(() => {
  clearTimeout(readingFailedTimer);
  clearTimeout(stopFailedTimer);
});

const publisher = computed(() => session.publisherOf(props.source.postPublisherId));
const publisherName = computed(() => publisher.value?.name ?? '');
/** A publisher carries no picture of its own: its brand is the stored favicon of a website among its sources. */
const brandFavicon = computed(() => {
  const postPublisherId = props.source.postPublisherId;
  if (!postPublisherId) return undefined;
  return session.overviews.value.find(
    (item) => item.postPublisherId === postPublisherId && item.family === PostSourceFamily.Site && item.faviconUrl,
  )?.faviconUrl;
});
const weekTrend = computed(() => props.source.newPostsDaily.slice(-7));
const weekTotal = computed(() =>
  new Intl.NumberFormat('en-GB').format(weekTrend.value.reduce((sum, value) => sum + value, 0)),
);
const needsAttention = computed(() => props.source.status === PostSourceOverviewState.NeedsAttention);
const method = computed(() => readMethodOf(props.source.family));
const openLabel = computed(() => (method.value === ReadMethod.Site ? 'Open the site' : 'Open source'));
const pipelines = computed(() =>
  session.pipelines.value.filter((pipeline) => pipeline.postSourceId === props.source.postSourceId),
);
const postSourceState = computed(
  () => props.source.postSourceStatus ?? session.postSourceOf(props.source.postSourceId)?.status,
);
const stateLabel = computed(() =>
  postSourceStateLabel({
    ...props.source,
    ...(postSourceState.value ? { postSourceStatus: postSourceState.value } : {}),
  }),
);
const readingActive = computed(() => postSourceState.value !== PostSourceStatus.Paused);
const canSetReading = computed(() => canOperate.value && can('sources:manage'));
const readingReason = computed(() =>
  postSourcePauseReason(postSourceState.value, props.source.postSourceStatus !== undefined),
);
const site = computed(() => {
  const url = webUrlOf(siteUrlOf(props.source.family, props.source.handle));
  return url && props.source.family === PostSourceFamily.Site ? new URL('/', url).href : url;
});
/** The newest run, whatever its outcome. */
const last = computed(() => props.source.lastPostFollowUpCapture);
/** A run in flight: the knob shows it live instead of the last successful run. */
const live = computed(() => last.value?.status === RunStatus.Running || last.value?.status === RunStatus.Queued);
/** The newest completed or partial run: the knob's age, when the source last gave posts. */
const success = computed(() => props.source.lastSuccessfulPostFollowUpCapture);
const lastFailed = computed(
  () => last.value?.status === RunStatus.Failed || lastPostFollowUpCaptureTone(last.value) === InertPillVariant.Danger,
);
const lastText = computed(() => {
  if (last.value?.status === RunStatus.Running) return PostSourceControlLabels.Running;
  if (last.value?.status === RunStatus.Queued) return PostSourceControlLabels.Queued;
  return success.value ? ageOf(success.value.at, now.value, true) : PostSourceControlLabels.On;
});
/**
 * The runs, one fact per line: a run in flight; else the last successful collection, when and what it gave, then the
 * latest run when it did not succeed, how it ended in warning text, or destructive for a failure.
 */
const lastHint = computed<TipLine[]>(() => {
  const collection = last.value;
  if (collection?.status === RunStatus.Running)
    return [{ text: 'Collecting now' }, { text: `queued ${whenOf(collection.at, now.value)}` }];
  if (collection?.status === RunStatus.Queued)
    return [{ text: 'Collection queued' }, { text: whenOf(collection.at, now.value) }];
  const good = success.value;
  const lines: TipLine[] = good
    ? [{ text: 'Last successful collection' }, { text: `${whenOf(good.at, now.value)} · ${good.newPosts} new` }]
    : [{ text: PostSourceControlLabels.NoCollectionYet }];
  if (collection && collection.status !== RunStatus.Completed && collection.status !== RunStatus.Partial)
    lines.push({
      text: [`Latest run ${whenOf(collection.at, now.value)}`, lastPostFollowUpCaptureNote(collection)]
        .filter(Boolean)
        .join(' · '),
      tone: collection.status === RunStatus.Failed ? TipTone.Danger : TipTone.Warning,
    });
  return lines;
});
/**
 * What holds the source back, one fact per line: a pause that still lasts, with why and until when; the newest refusal,
 * with when it came, unless a later successful collection outdates it; and the failures in a row. Empty while the
 * source reads normally, so its state line carries no tooltip.
 */
const healthTip = computed<TipLine[]>(() => {
  // An overview from a server that predates the health block carries none.
  const health: Partial<PostSourceHealthModel> = props.source.health ?? {};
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
    .filter((pipeline) => pipeline.status === PostSourceStatus.Active)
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
const nextAt = computed(() =>
  readingActive.value ? (nextStage.value?.nextDueAtUtc ?? props.source.nextPostFollowUpCaptureAt) : undefined,
);
/** Where the next run stands: scheduled, due, or late from 15 minutes past its time. */
const timing = computed(() => nextRunTiming(nextAt.value, now.value));
/** The next run's time has passed; `nextPostFollowUpCaptureWords` then reads `due · 4 min late`, the late minutes ticking. */
const due = computed(() => timing.value !== NextRunTiming.Scheduled);
/** The idle run control's clock and words colour by the timing; `scheduled` keeps the track's muted text. */
const TimingLook: Record<NextRunTiming, { icon: IconAdapter; tone?: string }> = {
  scheduled: { icon: Clock },
  due: { icon: Hourglass, tone: 'text-info' },
  late: { icon: ClockAlert, tone: TipLineClass.warning },
};
const timingLook = computed(() => TimingLook[timing.value]);
const scheduled = computed(
  () => readingActive.value && (!!nextAt.value || stageSchedules.value.some(isAutomaticSchedule)),
);
/** Nothing is scheduled: the idle run control reads "run now", with no clock. */
const unscheduled = computed(() => !scheduled.value && !nextAt.value);
const nextText = computed(() =>
  scheduled.value && !nextAt.value
    ? PostSourceControlLabels.Scheduled
    : nextPostFollowUpCaptureWords(nextAt.value, now.value, true),
);
/** The next run, one fact per line: which run, then when. */
const nextHint = computed<TipLine[]>(() => {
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
    postSourceProfileSchema(session.capabilities.value[props.source.postSourceId]?.configuration.scopeSchema)?.fixedUrl,
);
const canCollect = computed(
  () =>
    canOperate.value &&
    can('pipelines:run') &&
    props.source.family !== PostSourceFamily.Instagram &&
    !fixedPublisher.value,
);
const collectReason = computed(() => {
  if (!readingActive.value) return 'Enable this source to run a collection. Section choices are preserved.';
  if (postSourceState.value && postSourceState.value !== PostSourceStatus.Active)
    return 'This source is currently unavailable for collecting.';
  const permission = props.source.permission ?? session.postSourceOf(props.source.postSourceId)?.permission;
  if (permission && permission !== PostSourcePermission.Open && permission !== PostSourcePermission.Granted)
    return 'Reading permission is required before collecting this source.';
  if (!pipelines.value.length) return 'Configure a section in Settings before collecting.';
  if (!pipelines.value.some((pipeline) => pipeline.status !== PostSourceStatus.Paused))
    return 'Enable a section to run a collection.';
  if (
    !props.source.sections.some(
      (section) => !section.isPaused && (section.postFollowUpCaptureType || section.isCollecting),
    )
  )
    return 'Configure a collection action for a section before running it.';
  return '';
});

function isActive(status: RunStatus) {
  return status === RunStatus.Queued || status === RunStatus.Running;
}
/**
 * The source's queued and running runs, each with its status and what queued it: those loaded for its sections, and
 * its last collection while it is active and the loaded runs do not hold it.
 */
const activeRuns = computed(() => {
  const ids = new Set(pipelines.value.map((pipeline) => pipeline.id));
  const active: { status: string; trigger?: RunTriggerType }[] = session.runs.value
    .filter((run) => ids.has(run.pipelineId) && isActive(run.status))
    .map(({ status, triggerType: trigger }) => ({ status, trigger }));
  const collection = last.value;
  if (collection && isActive(collection.status) && !session.runs.value.some((run) => run.id === collection.runId))
    active.push({ status: collection.status, trigger: collection.triggerType });
  return active;
});
const running = computed(() => activeRuns.value.length > 0);
/**
 * The reading switch's words colour: red when the latest run failed; else warning while its age shows and the next run
 * is late, as the source falls behind.
 */
const readingTone = computed(() => {
  if (lastFailed.value) return TipLineClass.danger;
  return timing.value === NextRunTiming.Late && success.value && !live.value ? TipLineClass.warning : undefined;
});
/** A run-now collection is queued or running; a run whose server names no trigger counts as one, to stay safe. */
const manualRunning = computed(() =>
  activeRuns.value.some(({ trigger }) => (trigger ?? RunTriggerType.Manual) === RunTriggerType.Manual),
);
const runWords = computed(() =>
  activeRuns.value.every(({ status }) => status === RunStatus.Queued)
    ? PostSourceControlLabels.Queued
    : PostSourceControlLabels.Running,
);
/** What a press of the run control is doing; the runs themselves come from the session's data. */
const phase = ref<RunPhase>(RunPhase.Idle);
/** A pause or resume the server refused, shown on the reading switch for a moment. */
const readingFailed = ref(false);
watch(
  () => props.source.postSourceId,
  () => {
    phase.value = RunPhase.Idle;
    readingFailed.value = false;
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
const runOff = computed(() => runState.value === RunControlState.Disabled && !readingActive.value);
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
    return [{ text: 'The collection could not start. Press to try again.' }];
  return [...nextHint.value, { text: 'Run the configured collection now', tone: TipTone.Muted }];
});

/**
 * A run-now collection holds the switch until it is stopped, and so does a start or stop in flight; a scheduled run does
 * not: the source pauses while the run control keeps that run until it ends or is stopped.
 */
const readingWhy = computed(() => {
  if (!canSetReading.value) return '';
  if (readingReason.value) return readingReason.value;
  return readingActive.value &&
    (manualRunning.value || phase.value === RunPhase.Starting || phase.value === RunPhase.Stopping)
    ? 'Stop the run-now collection before pausing this source'
    : '';
});
const readingState = computed<ReadingControlState>(() => {
  if (canSetReading.value && (pending.value || readingWhy.value)) return ReadingControlState.Disabled;
  if (readingFailed.value) return ReadingControlState.Failed;
  return readingActive.value ? ReadingControlState.On : ReadingControlState.Off;
});
const readingLook = computed(() => {
  if (readingState.value === ReadingControlState.Failed)
    return { tone: KnobTrackTone.Danger, knob: KnobTone.Danger } as const;
  if (readingActive.value)
    return readingState.value === ReadingControlState.Disabled
      ? ({ tone: KnobTrackTone.On, knob: KnobTone.Off } as const)
      : ({ tone: KnobTrackTone.On, knob: KnobTone.Soft } as const);
  return canSetReading.value && readingState.value !== ReadingControlState.Disabled
    ? ({ tone: KnobTrackTone.Off, knob: KnobTone.Solid } as const)
    : ({ tone: KnobTrackTone.Off, knob: KnobTone.Off } as const);
});
const readingAttrs = computed(() => ({
  role: 'switch',
  'aria-checked': readingActive.value ? 'true' : 'false',
  'aria-label': `Read ${props.source.name}`,
  'aria-readonly': canSetReading.value ? undefined : 'true',
  'data-source-reading': '',
  'data-state': readingState.value,
}));
/** The reading switch's tooltip, one fact per line, its action last and muted: `Pause source` or `Resume source`. */
const readingTip = computed<TipLine[]>(() => {
  if (readingWhy.value) return [{ text: readingWhy.value }];
  if (readingState.value === ReadingControlState.Failed)
    return [{ text: 'The source could not be changed. Press to try again.' }];
  const facts = readingActive.value ? lastHint.value : [{ text: PostSourceControlLabels.Off }];
  if (!canSetReading.value) return facts;
  return [...facts, { text: readingActive.value ? 'Pause source' : 'Resume source', tone: TipTone.Muted }];
});

async function setReading(enabled: boolean) {
  if (!canSetReading.value || pending.value || readingWhy.value || enabled === readingActive.value) return;
  const postSourceId = props.source.postSourceId;
  clearTimeout(readingFailedTimer);
  readingFailed.value = false;
  const changed = await session.setPostSourcePaused(postSourceId, !enabled, { quiet: true });
  if (changed || props.source.postSourceId !== postSourceId) return;
  readingFailed.value = true;
  readingFailedTimer = setTimeout(() => (readingFailed.value = false), FailureShownMs);
}

async function startCollecting() {
  phase.value = RunPhase.Starting;
  const started = await session.collectNow(props.source.postSourceId, { quiet: true });
  if (phase.value === RunPhase.Starting) phase.value = started ? RunPhase.Idle : RunPhase.Failed;
}

async function stopCollecting() {
  clearTimeout(stopFailedTimer);
  phase.value = RunPhase.Stopping;
  const stopped = await session.stopPostSourceRuns(props.source.postSourceId, { quiet: true });
  if (phase.value !== RunPhase.Stopping) return;
  if (stopped && running.value) return;
  if (stopped || !running.value) {
    phase.value = RunPhase.Idle;
    return;
  }
  phase.value = RunPhase.StopFailed;
  stopFailedTimer = setTimeout(() => {
    if (phase.value === RunPhase.StopFailed) phase.value = RunPhase.Idle;
  }, FailureShownMs);
}

/** What the live region announces: a refused change, start or stop. */
const announcement = computed(() =>
  [
    readingState.value === ReadingControlState.Failed ? "Couldn't change the source" : '',
    stopFailed.value
      ? "Couldn't stop the collection"
      : runState.value === RunControlState.Failed
        ? "Couldn't start the collection"
        : '',
  ]
    .filter(Boolean)
    .join(' · '),
);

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
            <PostSourceAvatar
              :family="props.source.family"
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
            </PostSourceAvatar>
          </a>
        </Tooltip>
        <PostSourceAvatar
          v-else
          :family="props.source.family"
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
              <span class="sr-only">{{ postSourceTypeLabel(props.source.family) }} ·</span>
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
          <span
            :tabindex="readingWhy ? 0 : undefined"
            :aria-label="readingWhy || undefined"
            class="flex min-w-0 rounded-full @min-[48rem]/source:w-40"
            :class="FocusRing.Default"
          >
            <KnobButton
              :knob-side="readingActive ? KnobSide.End : KnobSide.Start"
              :tone="readingLook.tone"
              :knob-tone="readingLook.knob"
              :is-disabled="readingState === ReadingControlState.Disabled"
              :readonly="!canSetReading"
              v-bind="readingAttrs"
              @click="setReading(!readingActive)"
            >
              <template #knob>
                <Icon v-if="readingState === ReadingControlState.Failed" :icon="CircleAlert" :size="16" />
                <SlashedPlugIcon v-else-if="readingActive" :size="PostSourcePlugIconSize" />
                <Icon v-else :icon="Plug" :size="PostSourcePlugIconSize" class="rotate-45" fill="currentColor" />
              </template>
              <span
                v-if="readingState === ReadingControlState.Failed"
                class="min-w-0 truncate"
                :title="PostSourceControlLabels.UpdateFailed"
              >
                {{ PostSourceControlLabels.UpdateFailed }}
              </span>
              <span v-else-if="readingActive" class="flex min-w-0 items-center gap-1.5" :class="readingTone">
                <LastPostFollowUpCaptureIcon v-if="live || success" :status="live ? last?.status : undefined" />
                <span class="min-w-0 truncate" :title="lastText">
                  <span v-if="success && !live" class="sr-only">
                    {{ PostSourceControlLabels.LastSuccessfulCollection }}
                  </span>
                  {{ lastText }}
                </span>
              </span>
              <span v-else class="min-w-0 truncate" :title="PostSourceControlLabels.Off">
                {{ PostSourceControlLabels.Off }}
              </span>
            </KnobButton>
          </span>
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
              <span v-if="stopFailed" class="min-w-0 truncate" :title="PostSourceControlLabels.StopFailed">
                {{ PostSourceControlLabels.StopFailed }}
              </span>
              <span v-else-if="runActive" class="min-w-0 truncate" :title="runWords">{{ runWords }}</span>
              <span
                v-else-if="runState === RunControlState.Failed"
                class="min-w-0 truncate"
                :title="PostSourceControlLabels.StartFailed"
              >
                {{ PostSourceControlLabels.StartFailed }}
              </span>
              <span v-else-if="runOff" class="min-w-0 truncate" :title="PostSourceControlLabels.Off">
                {{ PostSourceControlLabels.Off }}
              </span>
              <span v-else-if="unscheduled" class="min-w-0 truncate" :title="PostSourceControlLabels.RunNow">
                {{ PostSourceControlLabels.RunNow }}
              </span>
              <template v-else>
                <Icon :icon="timingLook.icon" :size="14" class="shrink-0" :class="timingLook.tone" />
                <span
                  class="min-w-0 truncate"
                  :class="timingLook.tone"
                  :title="nextText"
                  v-bind="{ 'data-timing': timing }"
                >
                  <span class="sr-only">{{ PostSourceControlLabels.NextScheduledRun }}</span>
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
