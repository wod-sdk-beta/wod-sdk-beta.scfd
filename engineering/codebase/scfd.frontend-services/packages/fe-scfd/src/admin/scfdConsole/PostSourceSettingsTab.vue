<script setup lang="ts">
import { computed, onMounted, ref, useId, watch } from 'vue';
import { Button, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import { Card } from '@wow-two-beta/fe/presentation/display';
import { InputState, SwitchInput, TextInput } from '@wow-two-beta/fe/presentation/forms';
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
} from '@wow-two-beta/fe/presentation/overlays';
import { type ModelProcessingMode, type PostSourceOverviewModel, PostSourceState, WorkKind } from '../../contracts';
import ChoicePicker from './ChoicePicker.vue';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import PostSourceProfilePipelines from './PostSourceProfilePipelines.vue';
import { postSourceProfileSchema } from './PostSourceProfileSchema';
import { useScfdConsole, type SectionCheck } from './ScfdConsole';
import { ModelProcessingChoices, usePostSourceModelProcessing } from './UsePostSourceModelProcessing';
import {
  isCollected,
  isCollectedByStages,
  scheduleOf,
  usePostSourceSectionRows,
  type SectionRow,
} from './UsePostSourceSectionRows';
import { postSourcePauseReason, postSourceStateLabel } from './PostSourcePresentation';
import {
  checkChoiceOf,
  dateTimeOf,
  dueInWords,
  hoursOf,
  intervalWords,
  outcomeWords,
  paceWords,
  plural,
  whenOf,
} from './PostSourceWords';
import { existingPostPublisherWords, postPublisherKeyError } from './PostPublisherWords';
import { Padding, Radius } from '@wow-two-beta/fe/foundation/styles';
import { Glyph } from './PostGlyphs';
import { ButtonType } from '@wow-two-beta/fe/foundation/dom';
import { ReadState } from './ReadState';
import { PlaceKind } from './PlaceKind';
import { PostSourceTab } from './PostSourceTab';
import { MillisecondsPerSecond } from './TimeUnits';

/** The hours between captures when a section sets none (hours). @internal */
const DefaultCaptureHours = 6;

/** The intervals a section can be collected at, in hours. @internal */
const EveryHours = [1, 3, 6, 12, 24];
/** The reading paces an operator picks from, in seconds. @internal */
const PaceSeconds = [2, 5, 10, 30];
/** The page limits a section can stop after. @internal */
const PageLimits = Array.from({ length: 20 }, (_, index) => index + 1);

/**
 * A source's Settings, for operators only: every section the adapter lists, each with its collecting on or off, how often
 * it is collected and checked for changes and where it stops; how the source is read — on or off, its pace, and the
 * pause, failures in a row and last refusal that hold it back; and its publisher and name. **New publisher** declares
 * one under a typed name and key and files the source under it; a taken key or name creates nothing, files the source
 * under the publisher that holds it and says which. Catalog sections use the
 * adapter's URLs; custom profiles use its URL schema and run bounds. A source its catalog entry set up also reads
 * "Turned on for this instance" with **Turn off**, after a confirm that names every source the entry covers. Wide, the
 * sections take the main column and Reading and Publisher stack in a 22rem column beside it, as the post page lays out
 * its panels; narrow, everything stacks. Every panel is an SDK `Card` at the content padding step.
 */
defineOptions({ name: 'PostSourceSettingsTab' });
const props = defineProps<{ source: PostSourceOverviewModel }>();
const session = useScfdConsole();
const { pending, publishers, capabilities } = session;
const canManagePostSource = computed(() => session.canOperate.value && session.can('sources:manage'));
const canManagePipelines = computed(() => session.canOperate.value && session.can('pipelines:manage'));
const capabilityError = computed(() => session.capabilityErrors.value[props.source.postSourceId]);

const { rows, toggle } = usePostSourceSectionRows(() => props.source.postSourceId);
const metadata = computed(() => capabilities.value[props.source.postSourceId]);
const profileSchema = computed(() => postSourceProfileSchema(metadata.value?.configuration.scopeSchema));
const canCapture = computed(() => session.canCapture(props.source.postSourceId));
const canCheck = computed(() => metadata.value?.workKinds.includes(WorkKind.Check) ?? false);
const sectionsLabel = computed(() =>
  profileSchema.value?.fixedUrl ? 'Publisher' : profileSchema.value ? 'Profiles' : 'Sections',
);
/** The panels sit in two columns only when both the sections and the source panels show. */
const twoColumns = computed(() => canManagePipelines.value && canManagePostSource.value);

function everyOf(row: SectionRow) {
  return String(hoursOf(scheduleOf(row.pipeline, 'capture')?.every) ?? DefaultCaptureHours);
}
function everyChoices(row: SectionRow) {
  const current = Number(everyOf(row));
  return [...new Set([...EveryHours, current])]
    .sort((a, b) => a - b)
    .map((hours) => ({ value: String(hours), label: intervalWords(`PT${hours}H`) }));
}
function checkOf(row: SectionRow) {
  const check = scheduleOf(row.pipeline, 'check');
  return checkChoiceOf(check?.enabled ? check.every : undefined);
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

/* The source master pause leaves each section's own schedule and pause unchanged. */
const postSourceModel = computed(() => session.postSourceOf(props.source.postSourceId));
const postSourceState = computed(() => props.source.postSourceState ?? postSourceModel.value?.state);
const postSourceOn = computed(() => postSourceState.value !== PostSourceState.Paused);
const readingReason = computed(() =>
  postSourcePauseReason(postSourceState.value, props.source.postSourceState !== undefined),
);
function setPostSourceReading(on: boolean) {
  if (!canManagePostSource.value || pending.value || readingReason.value) return;
  void session.setPostSourcePaused(props.source.postSourceId, !on);
}
const {
  mode: modelProcessing,
  canChange: canChangeModelProcessing,
  setMode: setModelProcessing,
} = usePostSourceModelProcessing(() => props.source.postSourceId);
const modelNotes: Readonly<Record<ModelProcessingMode, string>> = {
  off: 'Nothing from this source is sent to a model, not even on an operator run.',
  manual:
    'Nothing queues on its own; operator runs that name its posts or list this source, and Post Content Processing stages started by hand, may use a model.',
  auto: 'New posts queue model processing, and scheduled Post Content Processing stages send saved text to their configured model.',
};
const pace = computed(() => String(Math.round(props.source.health.minDelayMs / 1000)));
/* What holds the reading back: a pause still running, failures in a row, the newest refusal. */
const pause = computed(() => {
  const { pausedUntil, pauseReason } = props.source.health;
  if (!pausedUntil || !(Date.parse(pausedUntil) > Date.now())) return undefined;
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
    ? { what: outcomeWords(last.outcome), when: whenOf(last.at), exact: dateTimeOf(last.at), message: last.message }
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
  const listed = catalogEntry.value?.postSources.map((source) => source.name) ?? [];
  if (listed.length) return listed;
  const named = session.postSources.value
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
  const done = await session.setCatalogPostSourceTurnedOn(catalogKey.value, false, entryName.value);
  if (done) session.navigation.value?.go({ kind: PlaceKind.Available });
}

/* Publisher and name. */
const name = ref(props.source.name);
const newPublisher = ref('');
const newPublisherKey = ref('');
/** What the last Create said when it created nothing. */
const existingPublisher = ref<string>();
const keyErrorId = useId();
const keyError = computed(() => postPublisherKeyError(newPublisherKey.value.trim()));
const canCreatePublisher = computed(
  () => !!newPublisher.value.trim() && !!newPublisherKey.value.trim() && !keyError.value,
);
/* Typing again drops the note; emptying the fields after a Create keeps it. */
watch([newPublisher, newPublisherKey], ([typedName, typedKey]) => {
  if (typedName || typedKey) existingPublisher.value = undefined;
});
watch(
  () => props.source.postSourceId,
  () => {
    existingPublisher.value = undefined;
  },
);
watch(
  () => props.source.name,
  (value) => {
    name.value = value;
  },
);
const publisherChoices = computed(() =>
  publishers.value.map((publisher) => ({ value: publisher.id, label: publisher.name })),
);
const publisherValue = computed(() => props.source.postPublisherId ?? '');

function fileUnder(value: string) {
  void session.updatePostSource(props.source.postSourceId, { postPublisherId: value });
}
async function createAndFile() {
  if (!canCreatePublisher.value) return;
  existingPublisher.value = undefined;
  const declared = await session.createPublisher({ key: newPublisherKey.value, name: newPublisher.value });
  if (!declared) return;
  newPublisher.value = '';
  newPublisherKey.value = '';
  const { publisher, isExisting } = declared;
  const filed = await session.updatePostSource(props.source.postSourceId, { postPublisherId: publisher.id });
  if (isExisting)
    existingPublisher.value = existingPostPublisherWords(publisher) + (filed ? ' This source is filed under it.' : '');
}
function saveName() {
  const value = name.value.trim();
  if (value && value !== props.source.name) void session.updatePostSource(props.source.postSourceId, { name: value });
}
</script>

<template>
  <div class="@container/settings min-w-0">
    <div
      class="grid min-w-0 items-start gap-5"
      :class="twoColumns && '@5xl/settings:grid-cols-[minmax(0,1fr)_22rem]'"
      v-bind="{ 'data-settings-grid': '' }"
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
        <div v-if="capabilityError" class="mt-2 flex flex-wrap items-center gap-3 text-sm" role="status">
          <p>{{ capabilityError }}</p>
          <Button :variant="ButtonVariant.Outline" @click="session.retryCapabilities(props.source.postSourceId)">
            Retry sections
          </Button>
        </div>
        <p v-else-if="!canCapture" class="mt-2 text-sm text-muted-foreground" role="status">
          {{
            metadata
              ? 'This source’s reader cannot collect on this server yet.'
              : 'Reading the sections this source’s reader lists…'
          }}
        </p>
        <div v-if="profileSchema?.fixedUrl" class="mt-4 grid gap-3">
          <p class="text-sm wrap-anywhere">{{ profileSchema.fixedUrl }}</p>
          <ConsoleLink
            :to="{ kind: PlaceKind.Source, id: props.source.postSourceId, tab: PostSourceTab.Pipelines }"
            class="text-sm font-semibold text-primary underline-offset-2 hover:underline"
          >
            Manage publisher pipeline
          </ConsoleLink>
        </div>
        <div v-else-if="profileSchema" class="mt-4">
          <PostSourceProfilePipelines :source="source" :schema="profileSchema" is-flat />
        </div>
        <div v-else class="mt-4">
          <!-- `relative` anchors the head that turns sr-only on narrow panes; unanchored, it sits against the page root and
               makes the whole document scroll. The panel's own padding insets the first and last columns. -->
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
                      :to="{ kind: PlaceKind.Source, id: props.source.postSourceId, tab: PostSourceTab.Pipelines }"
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
                      :choices="checkChoices"
                      :label="`How often ${row.label} is checked for changes`"
                      :is-disabled="pending || !canCheck"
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
              <tr v-if="!rows.length && metadata && !capabilityError">
                <td colspan="5" class="py-4 text-sm text-muted-foreground">This source’s reader lists no sections.</td>
              </tr>
            </tbody>
          </table>
        </div>
      </Card>

      <aside
        v-if="canManagePostSource"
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
            <dd class="flex items-center gap-2 font-semibold">
              <SwitchInput
                :model-value="!readingReason && postSourceOn"
                :is-disabled="pending || !!readingReason"
                v-bind="{ 'aria-label': `Read ${props.source.name}` }"
                @update:model-value="setPostSourceReading"
              />
              {{
                readingReason
                  ? postSourceStateLabel({ ...props.source, postSourceState })
                  : postSourceOn
                    ? 'Enabled'
                    : 'Disabled'
              }}
            </dd>
            <dt class="text-muted-foreground">Reading pace</dt>
            <dd>
              <ChoicePicker
                :model-value="pace"
                :choices="paceChoices"
                label="Reading pace"
                :is-disabled="pending"
                @update:model-value="(value) => session.setReadingPace(props.source.postSourceId, Number(value) * 1000)"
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
            <dd>
              <ChoicePicker
                :model-value="modelProcessing ?? 'off'"
                :choices="ModelProcessingChoices"
                :label="`Model processing for ${props.source.name}`"
                :is-disabled="!canChangeModelProcessing"
                placeholder="Unavailable"
                @update:model-value="setModelProcessing"
              />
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
          <p class="mt-3 text-xs text-muted-foreground">
            {{ readingReason || 'Disabling the source preserves each section’s settings.' }}
          </p>
          <p class="mt-2 text-xs text-muted-foreground">
            {{
              modelProcessing ? modelNotes[modelProcessing] : 'Model processing is unavailable until the source loads.'
            }}
          </p>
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
            <dd>
              <ChoicePicker
                :model-value="publisherValue"
                :choices="publisherChoices"
                label="Publisher"
                :is-disabled="pending"
                @update:model-value="fileUnder"
              />
            </dd>
            <dt class="text-muted-foreground">New publisher</dt>
            <dd>
              <form class="flex min-w-0 flex-wrap gap-2" aria-label="New publisher" @submit.prevent="createAndFile">
                <TextInput
                  v-model="newPublisher"
                  placeholder="Name a new publisher"
                  maxlength="120"
                  class="min-w-0 basis-full"
                  v-bind="{ 'aria-label': 'New publisher name' }"
                />
                <TextInput
                  v-model="newPublisherKey"
                  placeholder="Key, e.g. afisha"
                  :is-required="true"
                  :state="keyError ? InputState.Invalid : InputState.Default"
                  class="min-w-0 flex-1"
                  v-bind="{
                    'aria-label': 'New publisher key',
                    autocapitalize: 'off',
                    autocomplete: 'off',
                    spellcheck: false,
                    'aria-invalid': keyError ? true : undefined,
                    'aria-describedby': keyError ? keyErrorId : undefined,
                  }"
                />
                <Button
                  :type="ButtonType.Submit"
                  :variant="ButtonVariant.Outline"
                  :is-disabled="pending || !canCreatePublisher"
                >
                  Create
                </Button>
                <p v-if="keyError" :id="keyErrorId" class="basis-full text-destructive" role="alert">{{ keyError }}</p>
                <p v-if="existingPublisher" class="basis-full font-medium wrap-anywhere" role="status">
                  {{ existingPublisher }}
                </p>
              </form>
            </dd>
            <dt class="text-muted-foreground">Name</dt>
            <dd>
              <form class="flex min-w-0 flex-wrap gap-2" aria-label="Name" @submit.prevent="saveName">
                <TextInput v-model="name" maxlength="120" class="min-w-0 flex-1" v-bind="{ 'aria-label': 'Name' }" />
                <Button
                  :type="ButtonType.Submit"
                  :variant="ButtonVariant.Outline"
                  :is-disabled="pending || !name.trim() || name.trim() === props.source.name"
                >
                  Save
                </Button>
              </form>
            </dd>
            <dt class="text-muted-foreground">Reader</dt>
            <dd class="font-semibold">
              {{ metadata ? `${metadata.configuration.displayName}, from an adapter release` : '—' }}
            </dd>
          </dl>
        </Card>
      </aside>
    </div>
  </div>
</template>
