<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { SwitchInput } from '@wod-sdk-beta/fe/presentation/forms';
import {
  AlertModal,
  AlertModalAction,
  AlertModalCancel,
  AlertModalContent,
  ModalBody,
  ModalDescription,
  ModalFooter,
  ModalHeader,
  ModalTitle,
} from '@wod-sdk-beta/fe/presentation/overlays';
import {
  type ModelProcessingModeType,
  type ContentSourceOverviewModel,
  type ScheduleModel,
  ScheduleModeType,
  WorkType,
  ScfdScopeConstants,
} from '../../contracts';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import ContentSourceProfilePipelines from './ContentSourceProfilePipelines.vue';
import { contentSourceProfileSchema } from './ContentSourceProfileSchema';
import { useScfdConsole, type SectionCheck } from './ScfdConsole';
import { useContentSourceModelProcessing } from './UseContentSourceModelProcessing';
import {
  isCollected,
  isCollectedByStages,
  scheduleOf,
  useContentSourceSectionRows,
  type SectionRow,
} from './UseContentSourceSectionRows';
import {
  contentSourcePauseReason,
  contentSourceStateLabel,
  contentSourceUnavailableReason,
} from './ContentSourcePresentation';
import { checkChoiceOf, hoursOf, intervalWords, minutesOf, paceWords } from './CollectionScheduleWords';
import { dateTimeOf, dueInWords, whenOf } from './DateWords';
import { outcomeWords } from './RunWords';
import { plural } from './ContentSourceWords';
import { Padding, Radius } from '@wod-sdk-beta/fe/foundation/styles';
import { Glyph } from './PostGlyphs';
import { ReadState } from './ReadState';
import { PlaceKind } from './PlaceKind';
import { ContentSourceTab } from './ContentSourceTab';
import {
  MillisecondsPerSecond,
  MinutesPerDay,
  MinutesPerHour,
  MinutesPerWeek,
} from '../../to-extract/foundation/datetime/TimeUnits';
import { consoleNow } from './ConsoleClock';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { scheduleWords } from './PipelineSchedule';

/** The choice that stands for a saved schedule the listed choices cannot name. @internal */
const OwnSchedule = 'own';

/** The hours between captures when a section sets none (hours). @internal */
const DefaultCaptureHours = 6;

/** The intervals a section can be collected at, in hours. @internal */
const EveryHours = [1, 3, 6, 12, 24];
/** The reading paces an operator picks from, in seconds. @internal */
const PaceSeconds = [2, 5, 10, 30];
/** The page limits a section can stop after. @internal */
const PageLimits = Array.from({ length: 20 }, (_, index) => index + 1);

/** A source's Settings, for operators: its sections and schedules, how it is read, its publisher and name. */
defineOptions({ name: 'ContentSourceSettingsTab' });
const props = defineProps<{ source: ContentSourceOverviewModel }>();
const session = useScfdConsole();
const { pending, capabilities, pipelineState } = session;
const canManageContentSource = computed(
  () => session.canOperate.value && session.can(ScfdScopeConstants.contentSourcesManage),
);
const canManagePipelines = computed(() => session.canOperate.value && session.can(ScfdScopeConstants.pipelinesManage));
const capabilityError = computed(() => session.capabilityErrors.value[props.source.contentSourceId]);

const { rows, toggle } = useContentSourceSectionRows(() => props.source.contentSourceId);
const metadata = computed(() => capabilities.value[props.source.contentSourceId]);
const profileSchema = computed(() => contentSourceProfileSchema(metadata.value?.configuration.scopeSchema));
const canCapture = computed(() => session.canCapture(props.source.contentSourceId));
const canCheck = computed(() => metadata.value?.workTypes.includes(WorkType.Check) ?? false);
/** An unavailable source lists no work types, so its stored check schedule stays editable. */
const unavailableReason = computed(() => contentSourceUnavailableReason(props.source));
const sectionsLabel = computed(() =>
  profileSchema.value?.fixedUrl ? 'Publisher' : profileSchema.value ? 'Profiles' : 'Sections',
);
/** The panels sit in two columns only when both the sections and the source panels show. */
const twoColumns = computed(() => canManagePipelines.value && canManageContentSource.value);

/** A schedule in its own words when the choices cannot name it: a calendar, an adaptive interval, 90 minutes. */
function ownWords(schedule: ScheduleModel | undefined, canName: (minutes: number) => boolean) {
  if (!schedule) return undefined;
  const minutes = schedule.modeType === ScheduleModeType.Interval ? minutesOf(schedule.every) : undefined;
  return minutes !== undefined && canName(minutes) ? undefined : scheduleWords({ ...schedule, isEnabled: true });
}
function everyWords(row: SectionRow) {
  return ownWords(scheduleOf(row.pipeline, 'capture'), (minutes) => minutes > 0 && minutes % MinutesPerHour === 0);
}
function everyOf(row: SectionRow) {
  if (everyWords(row)) return OwnSchedule;
  return String(hoursOf(scheduleOf(row.pipeline, 'capture')?.every) ?? DefaultCaptureHours);
}
function everyChoices(row: SectionRow) {
  const own = everyWords(row);
  const hours = [...new Set([...EveryHours, ...(own ? [] : [Number(everyOf(row))])])].sort((a, b) => a - b);
  return [
    ...(own ? [{ value: OwnSchedule, label: own }] : []),
    ...hours.map((value) => ({ value: String(value), label: intervalWords(`PT${value}H`) })),
  ];
}
function checkWords(row: SectionRow) {
  const check = scheduleOf(row.pipeline, 'check');
  return check?.isEnabled
    ? ownWords(check, (minutes) => minutes === MinutesPerDay || minutes === MinutesPerWeek)
    : undefined;
}
function checkOf(row: SectionRow) {
  if (checkWords(row)) return OwnSchedule;
  const check = scheduleOf(row.pipeline, 'check');
  return checkChoiceOf(check?.isEnabled ? check.every : undefined);
}
/** A stored check the reader no longer lists can be turned off, and set to no other rate. */
function canTurnOffCheck(row: SectionRow) {
  return !canCheck.value && !unavailableReason.value && !!scheduleOf(row.pipeline, 'check')?.isEnabled;
}
function checkChoicesOf(row: SectionRow) {
  const own = checkWords(row);
  const offered = canTurnOffCheck(row)
    ? checkChoices.filter(({ value }) => value === 'off' || value === checkOf(row))
    : checkChoices;
  return own ? [{ value: OwnSchedule, label: own }, ...offered] : offered;
}
function pagesOf(row: SectionRow) {
  const limit = Number(row.pipeline?.limits['maxPages']);
  return Number.isFinite(limit) && limit > 0 ? String(limit) : '';
}
function pageChoices(row: SectionRow) {
  const current = Number(pagesOf(row));
  return [...new Set([...PageLimits, ...(current > 0 ? [current] : [])])]
    .sort((a, b) => a - b)
    .map((pages) => ({ value: String(pages), label: plural(pages, 'page') }));
}
const checkChoices = [
  { value: 'off', label: 'off' },
  { value: 'daily', label: 'daily' },
  { value: 'weekly', label: 'weekly' },
];

const readingReason = computed(() => contentSourcePauseReason(props.source.contentSourceStatus));
const { mode: modelProcessing, label: modelProcessingLabel } = useContentSourceModelProcessing(
  () => props.source.contentSourceId,
);
const modelNotes: Readonly<Record<ModelProcessingModeType, string>> = {
  off: 'Nothing from this source is sent to a model, not even on an operator run.',
  manual:
    'Nothing queues on its own; operator runs that name its posts or list this source, and Post Content Processing stages started by hand, may use a model.',
  auto: 'New posts queue model processing, and scheduled Post Content Processing stages send saved text to their configured model.',
};
const pace = computed(() => String(Math.round(props.source.health.minDelayMs / 1000)));
/* What holds the reading back: a pause still running, failures in a row, the newest refusal. */
const pause = computed(() => {
  const { pausedUntil, pauseReasonType: pauseReason } = props.source.health;
  if (!pausedUntil || !(Date.parse(pausedUntil) > consoleNow().getTime())) return undefined;
  return {
    until: whenOf(pausedUntil),
    due: dueInWords(pausedUntil),
    exact: dateTimeOf(pausedUntil),
    reason: pauseReason ? outcomeWords(pauseReason) : undefined,
  };
});
const failuresInRow = computed(() => props.source.health.consecutiveFailures);
const refusal = computed(() => {
  const last = props.source.health.lastRefusal;
  return last
    ? { what: outcomeWords(last.outcomeType), when: whenOf(last.at), exact: dateTimeOf(last.at), message: last.message }
    : undefined;
});
const paceChoices = computed(() =>
  [...new Set([...PaceSeconds, Number(pace.value)])]
    .sort((a, b) => a - b)
    .map((seconds) => ({ value: String(seconds), label: paceWords(seconds * MillisecondsPerSecond) })),
);

/* The instance gate: the source's catalog entry turns on and off with every source it set up. */
const catalogKey = computed(() => props.source.catalogKey || undefined);
const catalogEntry = computed(() => session.catalog.value.find((entry) => entry.key === catalogKey.value));
/** The entry's name for the confirm: the catalog's, else the source's own when the catalog has not loaded. */
const entryName = computed(() => catalogEntry.value?.name ?? props.source.name);
/** Every source the entry covers: the catalog's list, else the sources of the pool that share its key. */
const coveredNames = computed(() => {
  const listed = catalogEntry.value?.contentSources.map((source) => source.name) ?? [];
  if (listed.length) return listed;
  const named = session.contentSources.value
    .filter((source) => source.catalogKey === catalogKey.value)
    .map((source) => session.sourceName(source.id));
  return named.length ? named : [props.source.name];
});
const confirmOff = ref(false);
onMounted(() => {
  if (catalogKey.value && session.catalogState.value !== ReadState.Ready) void session.loadCatalog();
});
async function turnOff() {
  if (!catalogKey.value) return;
  const done = await session.setCatalogContentSourceTurnedOn(catalogKey.value, false, entryName.value);
  if (done) session.navigation.value?.go({ kind: PlaceKind.Available });
}

/* Publisher. */
const publisherName = computed(() => {
  const name = session.publisherOf(props.source.contentPublisherId)?.name;
  const isUnread = !!props.source.contentPublisherId && session.publisherState.value === ReadState.Unavailable;
  return name ?? (isUnread ? 'Could not be loaded' : '—');
});
</script>

<template>
  <div class="@container/settings min-w-0">
    <div
      class="grid min-w-0 items-start gap-5"
      :class="twoColumns && '@5xl/settings:grid-cols-[minmax(0,1fr)_22rem]'"
      v-bind="{ 'data-settings-grid': '', 'data-columns': twoColumns ? 2 : 1 }"
    >
      <Card
        v-if="canManagePipelines"
        :padding="Padding.Xl"
        :radius="Radius.Xxl"
        class="@container/sections min-w-0"
        v-bind="{ role: 'region', 'aria-label': sectionsLabel }"
      >
        <h2 class="text-lg font-semibold">{{ sectionsLabel }}</h2>
        <p class="mt-1 text-sm text-muted-foreground">
          {{
            profileSchema?.fixedUrl
              ? 'This source follows its declared publisher. Manage captures and limits in Pipelines.'
              : profileSchema
                ? 'Add a profile, then capture its posts when needed. Open its pipeline to inspect runs.'
                : 'Turn a section on to collect it. A section also turns on when a subscriber follows it.'
          }}
        </p>
        <ReadFailure
          v-if="capabilityError"
          what="The sections this source’s reader lists"
          :state="ReadState.Unavailable"
          :reason="capabilityError"
          :retry="() => session.retryCapabilities(props.source.contentSourceId)"
          class="mt-2"
        />
        <!-- The profile panel below says it itself. -->
        <p v-else-if="unavailableReason && !profileSchema" class="mt-2 text-sm text-muted-foreground" role="status">
          {{ unavailableReason }}
        </p>
        <p v-else-if="!canCapture && !unavailableReason" class="mt-2 text-sm text-muted-foreground" role="status">
          {{
            metadata
              ? 'This source’s reader cannot collect on this server yet.'
              : 'Reading the sections this source’s reader lists…'
          }}
        </p>
        <div v-if="profileSchema?.fixedUrl" class="mt-4 grid gap-3">
          <p class="text-sm wrap-anywhere">{{ profileSchema.fixedUrl }}</p>
          <ConsoleLink
            :to="{ kind: PlaceKind.Source, id: props.source.contentSourceId, tab: ContentSourceTab.Pipelines }"
            class="text-sm font-semibold text-primary underline-offset-2 hover:underline"
          >
            Manage publisher pipeline
          </ConsoleLink>
        </div>
        <div v-else-if="profileSchema" class="mt-4">
          <ContentSourceProfilePipelines :source="source" :schema="profileSchema" is-flat />
        </div>
        <p v-else-if="pipelineState === ReadState.Loading" class="mt-4 text-sm text-muted-foreground" role="status">
          Loading the sections…
        </p>
        <!-- Without the pipelines every section would read as not configured, and could be turned on twice. -->
        <ReadFailure
          v-else-if="!isReadKnown(pipelineState)"
          what="The sections’ settings"
          :state="pipelineState"
          :retry="session.refresh"
          class="mt-4"
        />
        <div v-else class="mt-4">
          <!-- `relative` anchors the head that turns sr-only on narrow panes; else the whole document scrolls. -->
          <table class="relative block w-full text-sm @min-[40rem]/sections:table" role="table">
            <thead class="@max-[40rem]/sections:sr-only" role="rowgroup">
              <tr class="border-b border-border text-left text-xs text-muted-foreground">
                <th class="py-2.5 pe-3 ps-0 font-semibold">Section</th>
                <th class="px-3 py-2.5 font-semibold">Collect</th>
                <th class="px-3 py-2.5 font-semibold">Every</th>
                <th class="px-3 py-2.5 font-semibold">Check for changes</th>
                <th class="py-2.5 pe-0 ps-3 font-semibold">Stop after</th>
              </tr>
            </thead>
            <tbody class="@max-[40rem]/sections:block" role="rowgroup">
              <tr
                v-for="row in rows"
                :key="row.key"
                class="border-b border-border last:border-b-0 @max-[40rem]/sections:grid @max-[40rem]/sections:grid-cols-[repeat(2,minmax(0,1fr))] @max-[40rem]/sections:gap-x-3 @max-[40rem]/sections:gap-y-3 @max-[40rem]/sections:py-4"
                role="row"
                v-bind="{ 'data-section': row.label }"
              >
                <th
                  scope="row"
                  role="rowheader"
                  class="min-w-0 wrap-anywhere text-start font-semibold @max-[40rem]/sections:col-span-full @min-[40rem]/sections:py-3 @min-[40rem]/sections:pe-3"
                >
                  {{ row.label }}
                </th>
                <td role="cell" class="@min-[40rem]/sections:px-3 @min-[40rem]/sections:py-3">
                  <span
                    aria-hidden="true"
                    class="mb-1 block text-xs text-muted-foreground @min-[40rem]/sections:hidden"
                  >
                    Collect
                  </span>
                  <SwitchInput
                    v-if="!isCollectedByStages(row)"
                    :model-value="isCollected(row)"
                    :is-disabled="pending || (!row.pipeline && !canCapture)"
                    v-bind="{ 'aria-label': `Collect ${row.label}` }"
                    @update:model-value="(on: boolean) => void toggle(row, on)"
                  />
                </td>
                <template v-if="row.pipeline">
                  <td
                    role="cell"
                    class="min-w-0 @min-[40rem]/sections:w-44 @min-[40rem]/sections:px-3 @min-[40rem]/sections:py-2"
                  >
                    <span
                      aria-hidden="true"
                      class="mb-1 block text-xs text-muted-foreground @min-[40rem]/sections:hidden"
                    >
                      Every
                    </span>
                    <ConsoleLink
                      v-if="isCollectedByStages(row)"
                      :to="{
                        kind: PlaceKind.Source,
                        id: props.source.contentSourceId,
                        tab: ContentSourceTab.Pipelines,
                      }"
                      class="text-sm font-medium text-primary underline-offset-2 hover:underline"
                    >
                      Collected by stages
                    </ConsoleLink>
                    <ChoicePicker
                      v-else
                      :model-value="everyOf(row)"
                      :choices="everyChoices(row)"
                      :label="`How often ${row.label} is collected`"
                      :is-disabled="pending"
                      @update:model-value="
                        (value) => session.saveSectionSchedule(row.pipeline!.id, { everyHours: Number(value) })
                      "
                    />
                  </td>
                  <td
                    role="cell"
                    class="min-w-0 @min-[40rem]/sections:w-36 @min-[40rem]/sections:px-3 @min-[40rem]/sections:py-2"
                  >
                    <span
                      aria-hidden="true"
                      class="mb-1 block text-xs text-muted-foreground @min-[40rem]/sections:hidden"
                    >
                      Check for changes
                    </span>
                    <ChoicePicker
                      :model-value="checkOf(row)"
                      :choices="checkChoicesOf(row)"
                      :label="`How often ${row.label} is checked for changes`"
                      :is-disabled="pending || (!canCheck && !unavailableReason && !canTurnOffCheck(row))"
                      @update:model-value="
                        (value) => session.saveSectionSchedule(row.pipeline!.id, { check: value as SectionCheck })
                      "
                    />
                  </td>
                  <td
                    role="cell"
                    class="min-w-0 @min-[40rem]/sections:w-36 @min-[40rem]/sections:py-2 @min-[40rem]/sections:ps-3 @min-[40rem]/sections:pe-0"
                  >
                    <span
                      aria-hidden="true"
                      class="mb-1 block text-xs text-muted-foreground @min-[40rem]/sections:hidden"
                    >
                      Stop after
                    </span>
                    <ChoicePicker
                      :model-value="pagesOf(row)"
                      :choices="pageChoices(row)"
                      :label="`Pages ${row.label} stops after`"
                      placeholder="no limit"
                      :is-disabled="pending"
                      @update:model-value="
                        (value) => session.saveSectionSchedule(row.pipeline!.id, { maxPages: Number(value) })
                      "
                    />
                  </td>
                </template>
                <td
                  v-else
                  colspan="3"
                  role="cell"
                  class="text-sm text-muted-foreground @max-[40rem]/sections:col-span-full @min-[40rem]/sections:px-3 @min-[40rem]/sections:py-3"
                >
                  Not configured
                </td>
              </tr>
              <tr v-if="!rows.length && metadata && !capabilityError && !unavailableReason">
                <td colspan="5" class="py-4 text-sm text-muted-foreground">This source’s reader lists no sections.</td>
              </tr>
            </tbody>
          </table>
        </div>
      </Card>

      <aside
        v-if="canManageContentSource"
        class="grid min-w-0 items-start gap-5 @2xl/settings:grid-cols-2"
        :class="twoColumns && '@5xl/settings:grid-cols-1'"
        aria-label="Reading and publisher"
      >
        <Card
          :padding="Padding.Xl"
          :radius="Radius.Xxl"
          class="@container/fields min-w-0"
          v-bind="{ role: 'region', 'aria-label': 'Reading' }"
        >
          <h2 class="text-lg font-semibold">Reading</h2>
          <dl
            class="mt-3 grid min-w-0 grid-cols-1 items-center gap-x-4 gap-y-2 text-sm @min-[25rem]/fields:grid-cols-[7.5rem_minmax(0,1fr)] [&>dd]:min-w-0 [&>dd]:mb-2 @min-[25rem]/fields:[&>dd]:mb-0"
          >
            <dt class="text-muted-foreground">Source</dt>
            <dd class="font-semibold" v-bind="{ 'data-setting': 'source-state' }">
              {{ readingReason ? contentSourceStateLabel(props.source) : 'Enabled' }}
            </dd>
            <dt class="text-muted-foreground">Reading pace</dt>
            <dd>
              <ChoicePicker
                :model-value="pace"
                :choices="paceChoices"
                label="Reading pace"
                :is-disabled="pending"
                @update:model-value="
                  (value) => session.setReadingPace(props.source.contentSourceId, Number(value) * 1000)
                "
              />
            </dd>
            <template v-if="pause">
              <dt class="text-muted-foreground">Paused until</dt>
              <dd class="flex flex-wrap items-baseline gap-x-1.5" v-bind="{ 'data-fact': 'paused-until' }">
                <span class="font-semibold" :title="pause.exact">{{ pause.until }}</span>
                <span v-if="pause.due" class="text-muted-foreground">· {{ pause.due }}</span>
              </dd>
              <template v-if="pause.reason">
                <dt class="text-muted-foreground">Pause reason</dt>
                <dd class="font-semibold" v-bind="{ 'data-fact': 'pause-reason' }">{{ pause.reason }}</dd>
              </template>
            </template>
            <template v-if="failuresInRow > 0">
              <dt class="text-muted-foreground">Failures in a row</dt>
              <dd class="font-semibold" v-bind="{ 'data-fact': 'failures-in-a-row' }">{{ failuresInRow }}</dd>
            </template>
            <template v-if="refusal">
              <dt class="text-muted-foreground">Last refusal</dt>
              <dd class="flex flex-wrap items-baseline gap-x-1.5" v-bind="{ 'data-fact': 'last-refusal' }">
                <span class="font-semibold" :title="refusal.exact">{{ refusal.what }}</span>
                <span class="text-muted-foreground">· {{ refusal.when }}</span>
                <span v-if="refusal.message" class="mt-1 basis-full text-xs text-muted-foreground wrap-anywhere">
                  {{ refusal.message }}
                </span>
              </dd>
            </template>
            <dt class="text-muted-foreground">Model processing</dt>
            <dd class="font-semibold" v-bind="{ 'data-setting': 'model-processing' }">
              {{ modelProcessingLabel ?? 'Unavailable' }}
            </dd>
            <template v-if="catalogKey">
              <dt class="text-muted-foreground">Instance</dt>
              <dd class="flex flex-wrap items-center gap-x-3 gap-y-2">
                <span class="font-semibold">Turned on for this instance</span>
                <Button :variant="ButtonVariant.Outline" :is-disabled="pending" @click="confirmOff = true">
                  Turn off
                </Button>
              </dd>
            </template>
          </dl>
          <div class="mt-3 grid gap-2 text-xs text-muted-foreground">
            <p v-if="readingReason">{{ readingReason }}</p>
            <p>
              {{
                modelProcessing
                  ? modelNotes[modelProcessing]
                  : 'Model processing is unavailable until the source loads.'
              }}
            </p>
          </div>
          <AlertModal v-if="catalogKey" v-model:open="confirmOff">
            <AlertModalContent>
              <ModalHeader>
                <ModalTitle class="flex items-center gap-2">
                  <PillIcon :name="Glyph.Attention" :size="18" />
                  Turn off {{ entryName }}?
                </ModalTitle>
                <ModalDescription>
                  It stops collecting, processing and delivering on this instance. Its posts, runs and settings stay,
                  and Available can turn it back on.
                </ModalDescription>
              </ModalHeader>
              <ModalBody class="space-y-2 text-sm">
                <p>
                  It covers {{ coveredNames.length === 1 ? 'this source' : `these ${coveredNames.length} sources` }}:
                </p>
                <ul class="list-disc ps-5" aria-label="Sources it covers">
                  <li v-for="covered in coveredNames" :key="covered">{{ covered }}</li>
                </ul>
              </ModalBody>
              <ModalFooter>
                <AlertModalCancel>Cancel</AlertModalCancel>
                <AlertModalAction @action="turnOff">Turn off</AlertModalAction>
              </ModalFooter>
            </AlertModalContent>
          </AlertModal>
        </Card>

        <Card
          :padding="Padding.Xl"
          :radius="Radius.Xxl"
          class="@container/fields min-w-0"
          v-bind="{ role: 'region', 'aria-label': 'Publisher' }"
        >
          <h2 class="text-lg font-semibold">Publisher</h2>
          <dl
            class="mt-3 grid min-w-0 grid-cols-1 items-center gap-x-4 gap-y-2 text-sm @min-[25rem]/fields:grid-cols-[7.5rem_minmax(0,1fr)] [&>dd]:min-w-0 [&>dd]:mb-2 @min-[25rem]/fields:[&>dd]:mb-0"
          >
            <dt class="text-muted-foreground">Publisher</dt>
            <dd class="font-semibold wrap-anywhere" v-bind="{ 'data-setting': 'publisher' }">
              {{ publisherName }}
            </dd>
            <dt class="text-muted-foreground">Name</dt>
            <dd class="font-semibold wrap-anywhere" v-bind="{ 'data-setting': 'name' }">{{ props.source.name }}</dd>
            <dt class="text-muted-foreground">Reader</dt>
            <dd class="font-semibold">
              {{
                unavailableReason
                  ? contentSourceStateLabel(props.source)
                  : metadata
                    ? `${metadata.configuration.displayName}, from an adapter release`
                    : '—'
              }}
            </dd>
          </dl>
        </Card>
      </aside>
    </div>
  </div>
</template>
