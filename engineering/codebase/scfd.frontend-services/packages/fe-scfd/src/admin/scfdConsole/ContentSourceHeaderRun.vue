<script setup lang="ts">
import { computed, onUnmounted, ref, watch } from 'vue';
import { CircleAlert, Clock, ClockAlert, FastForward, Hourglass, Square } from 'lucide-vue-next';
import { Icon, type IconAdapter } from '@wod-sdk-beta/fe/foundation/icons';
import { FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import {
  type ContentSourceOverviewModel,
  ContentSourceStatus,
  PipelineStatus,
  PlatformInstanceType,
  RunStatus,
  ScfdScopeConstants,
} from '../../contracts';
import {
  TooltipLines,
  tooltipLinesText,
  TooltipLineTone,
  TooltipLineToneClass,
  type TooltipLine,
} from '../../to-extract/presentation/overlays/tooltipLines';
import { NextRunTiming } from './CollectionScheduleWords';
import { activeRun } from './ConsoleFormat';
import { consoleTexts } from './ConsoleLanguage';
import { isReadKnown } from './ConsoleRead';
import { contentSourceProfileSchema } from './ContentSourceProfileSchema';
import { ContentSourceControlLabels } from './ContentSourceWords';
import { lastedOf } from './DateWords';
import KnobButton from './KnobButton.vue';
import { KnobSide } from './KnobSide';
import { KnobTone } from './KnobTone';
import { KnobTrackTone } from './KnobTrackTone';
import { ReadState } from './ReadState';
import { RunControlState } from './RunControlState';
import { RunPhase } from './RunPhase';
import { statusWords } from './RunWords';
import { useScfdConsole } from './ScfdConsole';
import { useContentSourceCapabilities } from './UseContentSourceCapabilities';
import { useContentSourceLastCollection } from './UseContentSourceLastCollection';
import { useContentSourceNextRun } from './UseContentSourceNextRun';

/** The header's run control: starts a collection, shows the one in flight and stops it; a refusal shows on it. */
defineOptions({ name: 'ContentSourceHeaderRun' });
const props = defineProps<{ source: ContentSourceOverviewModel; now: Date }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().pipelines.headerRun);
const { pending, canOperate, can } = session;
const { capabilities } = useContentSourceCapabilities(() => props.source.contentSourceId);
const { hint: lastHint } = useContentSourceLastCollection(
  () => props.source,
  () => props.now,
);
const {
  unavailableReason,
  pipelines,
  timing,
  due,
  unscheduled,
  text: nextText,
  hint: nextHint,
} = useContentSourceNextRun(
  () => props.source,
  () => props.now,
);

/** How long a refused stop stays red on its control. */
const FailureShownMs = 4000;
let stopFailedTimer: ReturnType<typeof setTimeout> | undefined;
onUnmounted(() => clearTimeout(stopFailedTimer));

/** The idle run control's clock and words colour by the timing; `scheduled` keeps the track's muted text. */
const TimingLook: Record<NextRunTiming, { icon: IconAdapter; tone?: string }> = {
  scheduled: { icon: Clock },
  due: { icon: Hourglass, tone: 'text-info' },
  late: { icon: ClockAlert, tone: TooltipLineToneClass.warning },
};
const timingLook = computed(() => TimingLook[timing.value]);
const fixedPublisher = computed(
  () => contentSourceProfileSchema(capabilities.value?.configuration.scopeSchema)?.fixedUrl,
);
const canCollect = computed(
  () =>
    canOperate.value &&
    can(ScfdScopeConstants.pipelinesRun) &&
    props.source.platformInstanceType !== PlatformInstanceType.Instagram &&
    !fixedPublisher.value,
);
const collectReason = computed(() => {
  if (unavailableReason.value) return unavailableReason.value;
  const words = texts.value;
  if (props.source.contentSourceStatus !== ContentSourceStatus.Active) return words.sourceUnavailable;
  if (!pipelines.value.length) {
    if (session.pipelineState.value === ReadState.Loading) return words.loadingSections;
    return isReadKnown(session.pipelineState.value) ? words.noSection : words.sectionsNotLoaded;
  }
  if (!pipelines.value.some((pipeline) => pipeline.status !== PipelineStatus.Paused)) return words.allPaused;
  if (
    !props.source.sections.some(
      (section) => !section.isPaused && (section.postFollowUpCaptureType || section.isCollecting),
    )
  )
    return words.noAction;
  return '';
});

/** The source's active run: a loaded one, else its last collection. */
const current = computed(() => {
  const ids = new Set(pipelines.value.map((pipeline) => pipeline.id));
  const loaded = session.runs.value.filter((run) => ids.has(run.pipelineId));
  // The stored run, so a run an unavailable source left queued can still be stopped.
  const collection = props.source.lastPostFollowUpCapture;
  const stored = collection && !session.runs.value.some((run) => run.id === collection.runId) ? [collection] : [];
  return activeRun<{ readonly status: RunStatus; readonly startedAtUtc?: string }>([...loaded, ...stored]);
});
const running = computed(() => current.value !== undefined);
/** The run's status and, while it is at work, how long it has lasted; a run that waits counts no time. */
const runWords = computed(() => {
  const { status = RunStatus.Running, startedAtUtc } = current.value ?? {};
  const startedAt = status === RunStatus.Running ? startedAtUtc : undefined;
  const words = statusWords(status);
  return {
    status: words,
    lasted: lastedOf(startedAt, true),
    title: [words, lastedOf(startedAt, false)].filter(Boolean).join(' · '),
  };
});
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
const runWhy = computed(() =>
  canCollect.value && runState.value === RunControlState.Disabled ? collectReason.value : '',
);
/** The idle run switch can be pressed: its knob is the lit button that starts a collection. */
const runPressable = computed(() => canCollect.value && !runWhy.value);
const runLook = computed(() => {
  if (stopFailed.value) return { side: KnobSide.End, tone: KnobTrackTone.Danger, knob: KnobTone.Danger } as const;
  if (runActive.value) return { side: KnobSide.End, tone: KnobTrackTone.On, knob: KnobTone.Stop } as const;
  if (runState.value === RunControlState.Failed)
    return { side: KnobSide.Start, tone: KnobTrackTone.Danger, knob: KnobTone.Danger } as const;
  if (runPressable.value) return { side: KnobSide.Start, tone: KnobTrackTone.Off, knob: KnobTone.Solid } as const;
  return { side: KnobSide.Start, tone: KnobTrackTone.Off, knob: KnobTone.Off } as const;
});
const runAttrs = computed(() => ({
  'aria-label': canCollect.value ? (runActive.value ? texts.value.stop : texts.value.collectNow) : undefined,
  'data-source-run': '',
  'data-state': runState.value,
}));
const runTip = computed<TooltipLine[]>(() => {
  const words = texts.value;
  if (stopFailed.value && canCollect.value) return [{ text: words.stopRefused }];
  if (runActive.value) return canCollect.value ? [{ text: words.stop }] : lastHint.value;
  if (!canCollect.value) return nextHint.value;
  if (runWhy.value) return [{ text: runWhy.value }];
  if (runState.value === RunControlState.Failed)
    return refusal.value
      ? [{ text: refusal.value, tone: TooltipLineTone.Danger }, { text: words.pressAgain }]
      : [{ text: words.startRefused }];
  return [...nextHint.value, { text: words.runConfigured, tone: TooltipLineTone.Muted }];
});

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
  if (stopFailed.value) return texts.value.notStopped;
  if (runState.value !== RunControlState.Failed) return '';
  return texts.value.notStarted(refusal.value);
});

function pressRun() {
  if (!canCollect.value || pending.value || runState.value === RunControlState.Disabled) return;
  if (runState.value === RunControlState.Running || stopFailed.value) void stopCollecting();
  else if (runState.value !== RunControlState.Starting && runState.value !== RunControlState.Stopping)
    void startCollecting();
}
</script>

<template>
  <Tooltip :content="tooltipLinesText(runTip)" :open-delay="200">
    <template #content><TooltipLines :lines="runTip" /></template>
    <span
      :tabindex="runWhy ? 0 : undefined"
      :aria-label="runWhy || undefined"
      class="flex min-w-0 rounded-full @min-[48rem]/source:max-w-56 @min-[48rem]/source:min-w-40"
      :class="FocusRing.Default"
    >
      <KnobButton
        :knob-side="runLook.side"
        :tone="runLook.tone"
        :knob-tone="runLook.knob"
        :is-disabled="!!runWhy"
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
        <!-- One line high, its last line on top: a control too narrow for both words shows the time and wraps the status away. -->
        <span
          v-else-if="runActive && runWords.lasted"
          class="flex h-[1lh] min-w-0 flex-wrap-reverse content-end overflow-hidden"
          :title="runWords.title"
        >
          <span class="whitespace-pre">{{ `${runWords.status} · ` }}</span>
          <span class="max-w-full truncate tabular-nums">{{ runWords.lasted }}</span>
        </span>
        <span v-else-if="runActive" class="min-w-0 truncate" :title="runWords.title">{{ runWords.status }}</span>
        <span
          v-else-if="runState === RunControlState.Failed"
          class="min-w-0 truncate"
          :title="ContentSourceControlLabels.StartFailed"
        >
          {{ ContentSourceControlLabels.StartFailed }}
        </span>
        <span v-else-if="unscheduled" class="min-w-0 truncate" :title="ContentSourceControlLabels.RunNow">
          {{ ContentSourceControlLabels.RunNow }}
        </span>
        <template v-else>
          <Icon :icon="timingLook.icon" :size="14" class="shrink-0" :class="timingLook.tone" />
          <span class="min-w-0 truncate" :class="timingLook.tone" :title="nextText" v-bind="{ 'data-timing': timing }">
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
</template>
