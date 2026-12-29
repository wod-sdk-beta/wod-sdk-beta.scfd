<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue';
import { Button, ButtonShape, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import {
  Modal,
  ModalBody,
  ModalClose,
  ModalContent,
  ModalDescription,
  ModalFooter,
  ModalHeader,
  ModalTitle,
  ModalTrigger,
  ModalSize,
} from '@wod-sdk-beta/fe/presentation/overlays';
import { type ScheduleModel, DiscoveryWalkType, PipelineStageKind, ScheduleModeType } from '../../contracts';
import type { PipelineStageModel, PipelineStageOptions } from '../../contracts/PipelineStagesModel';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import { consoleTexts } from './ConsoleLanguage';
import { failureText } from './FailureText';
import PillIcon from './PillIcon.vue';
import { useScfdConsole } from './ScfdConsole';
import { workLabelOf } from './PipelineActivity';
import {
  calendarCron,
  defaultCalendar,
  intervalMinutes,
  readCalendar,
  scheduleWords,
  walkWords,
  weekdayChoices,
} from './PipelineSchedule';
import { CoarseHitArea, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { Glyph } from './PostGlyphs';
import { ButtonType } from '@wod-sdk-beta/fe/foundation/dom';
import { ScheduleRepeat } from './ScheduleRepeat';
import { IsoDateLength, MaxDayOfMonth, SecondsPerMinute } from '../../to-extract/foundation/datetime/TimeUnits';

/** The schedule choice that keeps a saved calendar cron the editor cannot show. @internal */
const SavedMode = 'saved' as const;

/** A whitespace character. @internal */
const Whitespace = /\s/;

const props = defineProps<{ pipelineId: string; stage: PipelineStageModel; isDisabled?: boolean }>();
const emit = defineEmits<{ saved: [batchSize: number] }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().schedules.stage);
const formId = useId();
const open = ref(false);
const busy = ref(false);
const error = ref('');
/** A field of the dialog; under a finger it takes the height and the text size of the SDK's own fields. */
const inputClass =
  'w-full min-w-0 rounded-md border border-border bg-background px-3 py-2 text-sm placeholder:text-subtle-foreground pointer-coarse:min-h-11 pointer-coarse:text-base';
const name = computed(() => workLabelOf(props.stage.type));
/** The interval unit: seconds for Post FollowUp Capture, minutes for every other kind. */
const inSeconds = computed(() => props.stage.type === PipelineStageKind.PostFollowUpCapture);
const everyMinimum = computed(() => props.stage.limits.minIntervalSeconds / (inSeconds.value ? 1 : SecondsPerMinute));
const walkChoices = computed(() =>
  (['resume', 'full', 'new'] as const).map((value) => ({ value, label: walkWords(value) })),
);
const repeatChoices = computed(() =>
  Object.values(ScheduleRepeat).map((value) => ({ value, label: texts.value.repeats[value] })),
);
const monthDayChoices = computed(() => [
  ...Array.from({ length: MaxDayOfMonth }, (_, index) => ({ value: String(index + 1), label: String(index + 1) })),
  { value: 'L', label: texts.value.lastDay },
]);
const weekdays = computed(weekdayChoices);
const hostPace = computed(() => consoleTexts().schedules.hostPace);
const SavedReading = 'saved-reading@1';
const SharedRentalTerms = 'rental-terms@2';
const MaxPromptVersion = 2_147_483_647;
const DefaultTimeZone = 'Asia/Tashkent';
const BrowserTimeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
const TimeZones = Intl.supportedValuesOf?.('timeZone') ?? [];

const timeZoneChoices = computed(() =>
  [...new Set([DefaultTimeZone, 'UTC', BrowserTimeZone, props.stage.schedule?.timeZone, ...TimeZones])]
    .filter((zone): zone is string => !!zone)
    .map((zone) => ({ value: zone, label: zone })),
);
const scheduleChoices = computed(() => {
  const { modes } = texts.value;
  const choices: { value: ScheduleModel['modeType'] | 'saved'; label: string }[] = [
    { value: 'manual', label: modes.manual },
    { value: ScheduleModeType.Interval, label: modes.interval },
    { value: ScheduleModeType.Cron, label: modes.cron },
  ];
  const schedule = props.stage.schedule;
  if (schedule?.modeType === ScheduleModeType.Adaptive)
    choices.push({ value: ScheduleModeType.Adaptive, label: modes.adaptive });
  if (schedule?.modeType === ScheduleModeType.Cron && !readCalendar(schedule.cron)) {
    choices.push({ value: 'saved', label: modes.saved });
  }
  return choices;
});

function fieldsOf(stage: PipelineStageModel) {
  const schedule = stage.schedule;
  const calendar = readCalendar(schedule?.cron);
  return {
    mode:
      schedule?.modeType === ScheduleModeType.Cron && !calendar
        ? SavedMode
        : (schedule?.modeType ?? ScheduleModeType.Interval),
    enabled: schedule?.isEnabled ?? false,
    every: intervalCount(intervalMinutes(schedule?.every) ?? 60, stage.type),
    maxEvery: intervalCount(intervalMinutes(schedule?.maxEvery) ?? 120, stage.type),
    calendar: calendar ?? defaultCalendar(),
    startsOn: stage.options.startsOn ?? '',
    timeZone: schedule?.timeZone ?? DefaultTimeZone,
    titleContains: stage.options.titleContains ?? '',
    publishedSince: stage.options.publishedSinceUtc?.slice(0, IsoDateLength) ?? '',
    processor: stage.options.processor ?? (stage.processorKeys?.length ? SavedReading : ''),
    model: stage.options.model ?? '',
    promptVersion: stage.options.promptVersion ?? '',
    walk: stage.options.walkType ?? DiscoveryWalkType.Resume,
    gapMs: stage.options.gapMs ?? ('' as number | ''),
    parallel: stage.options.parallel ?? 1,
  };
}

/** A count of the kind's interval unit: seconds for Post FollowUp Capture, minutes for every other kind. */
function intervalCount(minutes: number, kind: PipelineStageModel['type']) {
  return kind === PipelineStageKind.PostFollowUpCapture ? Math.round(minutes * SecondsPerMinute) : Math.ceil(minutes);
}
const draft = ref(fieldsOf(props.stage));
const processorChoices = computed(() =>
  (props.stage.processorKeys ?? []).map((key) => ({
    value: key,
    label: props.stage.processorLabels?.[key] ?? key,
  })),
);
const showsModel = computed(
  () => props.stage.type === PipelineStageKind.PostContentProcessing && draft.value.processor !== SavedReading,
);
const usesSharedModel = computed(
  () => props.stage.type === PipelineStageKind.PostContentProcessing && draft.value.processor === SharedRentalTerms,
);
const selectedModel = computed(() => (showsModel.value ? draft.value.model.trim() : ''));
const hasCalendar = computed(() => draft.value.mode === ScheduleModeType.Cron || draft.value.mode === SavedMode);
const needsTimeZone = computed(
  () => hasCalendar.value || (draft.value.mode !== ScheduleModeType.Manual && !!props.stage.schedule?.window),
);
watch(open, (visible) => {
  if (visible) {
    draft.value = fieldsOf(props.stage);
    error.value = '';
  }
});

function changeOpen(value: boolean) {
  if (!busy.value) open.value = value;
}

function intervalValue(count: number, previous?: string) {
  const kind = props.stage.type;
  return previous && intervalCount(intervalMinutes(previous) ?? 0, kind) === count
    ? previous
    : `PT${count}${inSeconds.value ? 'S' : 'M'}`;
}

/** What a save sends for the stage's requests: the gap and the parallel fetches, or why one is refused. */
function pacingOf(fields: ReturnType<typeof fieldsOf>): Pick<PipelineStageOptions, 'gapMs' | 'parallel'> | string {
  const stored = props.stage.options;
  const { maxGapMs, maxParallel } = props.stage.limits;
  const gap = fields.gapMs === '' ? undefined : Number(fields.gapMs);
  if (gap !== undefined && (!Number.isInteger(gap) || gap < 0 || gap > maxGapMs))
    return texts.value.errors.gap(maxGapMs);
  const parallel = props.stage.type === PipelineStageKind.PostFollowUpCapture ? Number(fields.parallel) : undefined;
  if (parallel !== undefined && (!Number.isInteger(parallel) || parallel < 1 || parallel > maxParallel))
    return texts.value.errors.parallel(maxParallel);
  return {
    ...(gap !== undefined ? { gapMs: gap } : {}),
    ...(parallel !== undefined && (parallel > 1 || stored.parallel !== undefined) ? { parallel } : {}),
  };
}

async function save() {
  if (!session.client.value || busy.value) return;
  const fields = draft.value;
  const previous = props.stage.schedule;
  const mode = fields.mode === SavedMode ? ScheduleModeType.Cron : fields.mode;
  const cron =
    fields.mode === SavedMode
      ? previous?.cron
      : mode === ScheduleModeType.Cron
        ? calendarCron(fields.calendar)
        : undefined;
  if (mode === ScheduleModeType.Cron && !cron) {
    error.value = texts.value.errors.calendar;
    return;
  }
  const model = selectedModel.value;
  const promptVersion = usesSharedModel.value ? Number(fields.promptVersion) : undefined;
  if (promptVersion !== undefined) {
    const separator = model.indexOf('/');
    if (separator <= 0 || separator === model.length - 1 || Whitespace.test(model)) {
      error.value = texts.value.errors.modelRoute;
      return;
    }
    if (!Number.isInteger(promptVersion) || promptVersion < 1 || promptVersion > MaxPromptVersion) {
      error.value = texts.value.errors.promptVersion(MaxPromptVersion);
      return;
    }
  }
  const publishedSinceUtc = fields.publishedSince
    ? fields.publishedSince === props.stage.options.publishedSinceUtc?.slice(0, IsoDateLength)
      ? props.stage.options.publishedSinceUtc
      : `${fields.publishedSince}T00:00:00Z`
    : undefined;
  const pacing = props.stage.type === PipelineStageKind.PostContentProcessing ? {} : pacingOf(fields);
  if (typeof pacing === 'string') {
    error.value = pacing;
    return;
  }
  const stage: PipelineStageOptions = {
    batchSize: props.stage.options.batchSize,
    ...(props.stage.type === PipelineStageKind.PostPreviewCapture ? { walkType: fields.walk } : {}),
    ...pacing,
    ...(mode === ScheduleModeType.Cron && fields.startsOn ? { startsOn: fields.startsOn } : {}),
    ...(props.stage.type === PipelineStageKind.PostContentProcessing
      ? {
          ...(fields.titleContains.trim() ? { titleContains: fields.titleContains.trim() } : {}),
          ...(publishedSinceUtc ? { publishedSinceUtc } : {}),
          ...(fields.processor ? { processor: fields.processor } : {}),
          ...(model ? { model } : {}),
          ...(promptVersion !== undefined ? { promptVersion } : {}),
        }
      : {}),
  };
  const setting: Omit<ScheduleModel, 'id' | 'nextDueAtUtc'> = {
    type: props.stage.type,
    modeType: mode,
    isEnabled: fields.enabled && mode !== ScheduleModeType.Manual,
    timeZone: needsTimeZone.value ? fields.timeZone.trim() : (previous?.timeZone ?? DefaultTimeZone),
    ...(mode === ScheduleModeType.Interval || mode === ScheduleModeType.Adaptive
      ? { every: intervalValue(fields.every, previous?.every) }
      : {}),
    ...(mode === ScheduleModeType.Adaptive ? { maxEvery: intervalValue(fields.maxEvery, previous?.maxEvery) } : {}),
    ...(cron ? { cron } : {}),
    ...(previous?.window ? { window: previous.window } : {}),
    stage,
  };
  error.value = '';
  busy.value = true;
  try {
    const result = await session.writeStage((api, signal) =>
      api.pipelineStages.save(props.pipelineId, setting, signal),
    );
    if (result?.ok) {
      open.value = false;
      emit('saved', stage.batchSize);
    } else if (result) error.value = failureText(result.failure) || texts.value.errors.notSaved;
  } finally {
    busy.value = false;
  }
}
</script>

<template>
  <Modal :open="open" @update:open="changeOpen">
    <ModalTrigger as-child>
      <Button
        :size="Size.Xs"
        :variant="ButtonVariant.Outline"
        :shape="ButtonShape.Pill"
        is-multiline
        :is-disabled="isDisabled"
        :aria-label="texts.scheduleFor(name)"
      >
        <PillIcon :name="Glyph.Clock" />
        {{ scheduleWords(stage.schedule) }}
      </Button>
    </ModalTrigger>
    <ModalContent :size="ModalSize.Lg">
      <ModalHeader>
        <!-- The close button sits over the top right corner, so the title wraps before it. -->
        <ModalTitle class="pr-8 leading-snug">{{ texts.title(name) }}</ModalTitle>
        <ModalDescription>{{ texts.description }}</ModalDescription>
        <ModalClose />
      </ModalHeader>
      <ModalBody>
        <form :id="formId" class="grid grid-cols-1 gap-4" @submit.prevent="save">
          <div class="grid grid-cols-1 items-start gap-3 sm:grid-cols-2">
            <div class="grid min-w-0 grid-cols-1 gap-1.5 text-sm">
              <span>{{ texts.schedule }}</span>
              <ChoicePicker
                v-model="draft.mode"
                :choices="scheduleChoices"
                :label="texts.schedule"
                :is-disabled="busy"
              />
            </div>
            <label
              v-if="draft.mode === ScheduleModeType.Interval || draft.mode === ScheduleModeType.Adaptive"
              class="grid gap-1.5 text-sm"
            >
              {{ inSeconds ? texts.everySeconds : texts.everyMinutes }}
              <input v-model.number="draft.every" type="number" :min="everyMinimum" required :class="inputClass" />
            </label>
            <label v-if="draft.mode === ScheduleModeType.Adaptive" class="grid gap-1.5 text-sm">
              {{ inSeconds ? texts.maxSeconds : texts.maxMinutes }}
              <input v-model.number="draft.maxEvery" type="number" :min="draft.every" required :class="inputClass" />
            </label>
          </div>
          <template v-if="draft.mode === ScheduleModeType.Cron">
            <div class="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <div class="grid min-w-0 grid-cols-1 gap-1.5 text-sm">
                <span>{{ texts.repeat }}</span>
                <ChoicePicker
                  v-model="draft.calendar.repeat"
                  :choices="repeatChoices"
                  :label="texts.repeat"
                  :is-disabled="busy"
                />
              </div>
              <label class="grid gap-1.5 text-sm">
                {{ texts.runAt }}
                <input v-model="draft.calendar.time" type="time" required :class="inputClass" />
              </label>
            </div>
            <fieldset v-if="draft.calendar.repeat === ScheduleRepeat.Weekly" class="min-w-0">
              <legend class="mb-2 text-sm">{{ texts.weekdays }}</legend>
              <div class="flex flex-wrap gap-2 [--coarse-hit-gap:10px]">
                <label
                  v-for="day in weekdays"
                  :key="day.value"
                  class="relative inline-flex cursor-pointer items-center gap-1.5 rounded-md border border-border px-2.5 py-2 text-sm has-checked:border-primary/50 has-checked:bg-primary/10"
                  :class="CoarseHitArea.After"
                >
                  <input v-model="draft.calendar.weekdays" :value="day.value" type="checkbox" :aria-label="day.name" />
                  {{ day.label }}
                </label>
              </div>
            </fieldset>
            <div
              v-if="draft.calendar.repeat === ScheduleRepeat.Monthly"
              class="grid min-w-0 grid-cols-1 gap-1.5 text-sm sm:max-w-[50%]"
            >
              <span>{{ texts.monthDay }}</span>
              <ChoicePicker
                v-model="draft.calendar.monthDay"
                :choices="monthDayChoices"
                :label="texts.monthDay"
                :is-disabled="busy"
              />
            </div>
          </template>
          <template v-if="draft.mode !== ScheduleModeType.Manual">
            <div v-if="needsTimeZone" class="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <label v-if="hasCalendar" class="grid gap-1.5 text-sm">
                {{ texts.startDate }}
                <input v-model="draft.startsOn" type="date" :class="inputClass" />
              </label>
              <div class="grid min-w-0 grid-cols-1 gap-1.5 text-sm">
                <span>{{ hasCalendar ? texts.timeZone : texts.windowTimeZone }}</span>
                <ChoicePicker
                  v-model="draft.timeZone"
                  :choices="timeZoneChoices"
                  :label="texts.timeZone"
                  is-searchable
                  has-trigger-width
                  :is-disabled="busy"
                />
              </div>
            </div>
            <label class="relative flex w-fit items-center gap-2 text-sm" :class="CoarseHitArea.After">
              <input v-model="draft.enabled" type="checkbox" />
              {{ texts.enable }}
            </label>
          </template>
          <fieldset
            v-if="stage.type !== PipelineStageKind.PostContentProcessing"
            class="grid min-w-0 grid-cols-1 gap-3 border-t border-border pt-3 sm:grid-cols-2"
          >
            <legend class="px-1 text-sm font-medium">{{ texts.requests }}</legend>
            <div
              v-if="stage.type === PipelineStageKind.PostPreviewCapture"
              class="grid min-w-0 grid-cols-1 gap-1.5 text-sm sm:col-span-2"
            >
              <span>{{ texts.walk }}</span>
              <ChoicePicker v-model="draft.walk" :choices="walkChoices" :label="texts.walk" :is-disabled="busy" />
            </div>
            <label class="grid gap-1.5 text-sm">
              {{ texts.gap }}
              <input
                v-model.number="draft.gapMs"
                type="number"
                min="0"
                :max="stage.limits.maxGapMs"
                step="1"
                :placeholder="hostPace"
                :disabled="busy"
                :class="inputClass"
              />
            </label>
            <label v-if="stage.type === PipelineStageKind.PostFollowUpCapture" class="grid gap-1.5 text-sm">
              {{ texts.parallel }}
              <input
                v-model.number="draft.parallel"
                type="number"
                min="1"
                :max="stage.limits.maxParallel"
                step="1"
                :disabled="busy"
                :class="inputClass"
              />
            </label>
            <p class="text-sm text-muted-foreground sm:col-span-2">
              {{ texts.pacingNote }}
            </p>
          </fieldset>
          <fieldset
            v-if="stage.type === PipelineStageKind.PostContentProcessing"
            class="grid min-w-0 grid-cols-1 gap-3 border-t border-border pt-3 sm:grid-cols-2"
          >
            <legend class="px-1 text-sm font-medium">{{ texts.processing }}</legend>
            <div v-if="processorChoices.length" class="grid min-w-0 grid-cols-1 gap-1.5 text-sm sm:col-span-2">
              <span>{{ texts.processor }}</span>
              <ChoicePicker
                v-model="draft.processor"
                :choices="processorChoices"
                :label="texts.processor"
                :is-disabled="busy"
              />
            </div>
            <label class="grid gap-1.5 text-sm">
              {{ texts.titleContains }}
              <input v-model="draft.titleContains" :maxlength="stage.limits.maxTitleFilterLength" :class="inputClass" />
            </label>
            <label class="grid gap-1.5 text-sm">
              {{ texts.publishedSince }}
              <input v-model="draft.publishedSince" type="date" :class="inputClass" />
            </label>
            <label v-if="showsModel" class="grid gap-1.5 text-sm" :class="{ 'sm:col-span-2': !usesSharedModel }">
              {{ usesSharedModel ? texts.modelRoute : texts.model }}
              <input
                v-model="draft.model"
                :maxlength="stage.limits.maxModelLength"
                :placeholder="usesSharedModel ? 'provider/model' : texts.localProcessor"
                :required="usesSharedModel"
                :class="inputClass"
              />
            </label>
            <label v-if="usesSharedModel" class="grid gap-1.5 text-sm">
              {{ texts.promptVersion }}
              <input
                v-model.number="draft.promptVersion"
                type="number"
                min="1"
                :max="MaxPromptVersion"
                step="1"
                required
                :class="inputClass"
              />
            </label>
          </fieldset>
          <p v-if="error" class="text-sm text-destructive" role="alert">{{ error }}</p>
        </form>
      </ModalBody>
      <ModalFooter>
        <Button :size="Size.Sm" :variant="ButtonVariant.Outline" :is-disabled="busy" @click="open = false">
          {{ texts.cancel }}
        </Button>
        <Button :size="Size.Sm" :type="ButtonType.Submit" :form="formId" :is-loading="busy" :is-disabled="busy">
          {{ texts.save }}
        </Button>
      </ModalFooter>
    </ModalContent>
  </Modal>
</template>
