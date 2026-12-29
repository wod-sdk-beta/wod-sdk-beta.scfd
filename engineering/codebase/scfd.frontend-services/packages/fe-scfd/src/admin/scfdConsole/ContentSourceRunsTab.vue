<script setup lang="ts">
import { RefreshCw } from 'lucide-vue-next';
import { computed, ref, shallowRef, useTemplateRef, watch } from 'vue';
import {
  cursorPaging,
  LoadMorePageExtensions,
  useLoadMore,
  LoadMorePhase,
  LoadMoreStateExtensions,
} from '@wod-sdk-beta/fe/foundation/virtualization';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import {
  Button,
  LoadMoreButton,
  NewItemsButton,
  ButtonShape,
  ButtonVariant,
} from '@wod-sdk-beta/fe/presentation/actions';
import { Tag, TagShape, TagVariant, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { DataRegion } from '@wod-sdk-beta/fe/presentation/feedback';
import { FilterSummary } from '@wod-sdk-beta/fe/presentation/forms';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import ConsoleLink from './ConsoleLink.vue';
import {
  ContentSourceRunLimits,
  type RunModel,
  type ContentSourceOverviewModel,
  type ContentSourceRunCounts,
  type ContentSourceRunQuery,
  RunStatus,
} from '../../contracts';

import PillIcon from './PillIcon.vue';
import ContentSourceFilterPills from './ContentSourceFilterPills.vue';
import WorkerOffNotice from './WorkerOffNotice.vue';
import { useScfdConsole } from './ScfdConsole';
import { useConsoleAddress } from './UseConsoleAddress';

import { sectionGlyphOf, Glyph } from './PostGlyphs';

import { activityDayRangeOf } from './ContentSourceActivityCells';

import {
  ContentSourceFilterBarAttribute,
  contentSourceFilterBarClass,
  contentSourceFilterSummaryLabels,
  contentSourceNewItemsClass,
} from './ContentSourceHeadStyles';

import {
  runCountParts,
  runKindWords,
  RunTones,
  WorkInitials,
  workLabelOf,
  type RunCountPart,
} from './PipelineActivity';

import { contentSourceStateLabel } from './ContentSourcePresentation';
import { ageOf, dateTimeOf, tookWords, utcDayOf, whenOf } from './DateWords';
import { outcomeWords, runProblem, statusWords } from './RunWords';
import { CoarseHitArea, Size, Tone, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { consoleNow } from './ConsoleClock';
import { timed } from './ConsoleRead';

import { ContentSourceTab } from './ContentSourceTab';

import { RunsFilter } from './RunsFilter';
import { useTextFilterAddress } from '../../to-extract/router/hooks/UseFilterAddress';

/** A source's runs, newest first, under the shared filter bar; `day` narrows them to one UTC day. */
defineOptions({ name: 'ContentSourceRunsTab' });
const props = defineProps<{
  source: ContentSourceOverviewModel;
  /** The UTC day the run list filters by. A malformed day is ignored. */
  day?: string;
}>();
const session = useScfdConsole();
const filter = ref<string>(RunsFilter.All);
useTextFilterAddress({ filter: { state: filter, unset: RunsFilter.All } }, useConsoleAddress());
/** The day's `[from, to)` bounds, by the time a run finished. */
const dayRange = computed(() => activityDayRangeOf(props.day));
/** Opens the runs of every day under `chip`; All needs no filter in the address. */
function showEveryDay(chip: string) {
  session.navigation.value?.go({
    kind: PlaceKind.Source,
    id: props.source.contentSourceId,
    tab: ContentSourceTab.Runs,
    ...(chip === RunsFilter.All ? {} : { filter: chip }),
  });
}
/** Drops the day from the address; the chosen chip stays. */
function clearDay() {
  showEveryDay(filter.value);
}
/** Clears the chip back to All and the day with it. */
function clearAll() {
  // With a day set the address resets the chip too: writing the chip here would cancel the move that drops the day.
  if (dayRange.value) showEveryDay(RunsFilter.All);
  else filter.value = RunsFilter.All;
}
const expanded = ref<string>();
const table = useTemplateRef<HTMLTableElement>('table');
/** A run's targets: the full 44px reach in the table layout, the card layout's 4px gap split between neighbours. */
const denseHitArea = `relative ${CoarseHitArea.After} @max-[46rem]:pointer-coarse:after:min-h-0! @max-[46rem]:pointer-coarse:after:h-[calc(100%+4px)]!`;
/** A finding's targets: the same, set 6px lower in the card layout, under the stage label's reach. */
const findingHitArea = `${denseHitArea} @max-[46rem]:pointer-coarse:after:mt-1.5`;
/** The last counts the server sent, kept across a filter change; until the first land the chips show a stand-in. */
const counts = shallowRef<ContentSourceRunCounts>();

const pipelineIds = computed(
  () =>
    new Set([
      ...props.source.sections.map((section) => section.pipelineId),
      ...session.pipelines.value
        .filter((item) => item.contentSourceId === props.source.contentSourceId)
        .map((item) => item.id),
    ]),
);
const selection = computed<ContentSourceRunQuery>(() => ({
  ...(filter.value === RunsFilter.All
    ? {}
    : filter.value === RunsFilter.Attention
      ? { isAttentionNeeded: true }
      : { pipelineId: filter.value }),
  ...(dayRange.value ?? {}),
}));
const isFiltered = computed(() => filter.value !== RunsFilter.All || dayRange.value !== undefined);

const loader = useLoadMore<RunModel, string, ContentSourceRunCounts>({
  source: cursorPaging(async ({ cursor, limit, signal }) => {
    const result = await session.client.value!.listContentSourceRuns(
      props.source.contentSourceId,
      { ...selection.value, ...(cursor ? { pageToken: cursor } : {}), pageSize: limit },
      timed(signal),
    );
    if (!result.ok) return result;
    return {
      ok: true as const,
      value: { ...LoadMorePageExtensions.fromTokenPage(result.value), meta: result.value.counts },
    };
  }),
  key: (run) => run.id,
  list: table,
  query: () => [props.source.contentSourceId, filter.value, dayRange.value?.from ?? ''],
  isEnabled: () => session.client.value !== null,
  pageSizes: { minimum: ContentSourceRunLimits.default, maximum: ContentSourceRunLimits.max },
  estimatedRowHeight: 48,
  isSameItem: (current, next) =>
    current.status === next.status &&
    current.finishedAtUtc === next.finishedAtUtc &&
    current.completionReasonType === next.completionReasonType &&
    current.isAttentionNeeded === next.isAttentionNeeded,
  onFailure: (failure, phase) =>
    session.reportReadFailure(
      phase === LoadMorePhase.Next ? 'Could not load older runs.' : 'Could not load runs.',
      failure,
    ),
});
// `@wod-sdk-beta/fe/query`'s `useRefresh` needs TanStack, which this package does not take; the button waits here.
const refreshing = ref(false);
async function refresh() {
  refreshing.value = true;
  try {
    await loader.refresh();
  } finally {
    refreshing.value = false;
  }
}

watch(loader.meta, (meta) => {
  if (meta) counts.value = meta;
});
watch(
  () => props.source.contentSourceId,
  () => {
    counts.value = undefined;
    // The address may already hold the new source's filter; only another source's section is dropped.
    const isSection = filter.value !== RunsFilter.All && filter.value !== RunsFilter.Attention;
    if (isSection && !pipelineIds.value.has(filter.value)) filter.value = RunsFilter.All;
  },
);
// The pool reads the runs again when one changes; one that starts or changes state here refreshes the head.
const runSignature = computed(() =>
  [...pipelineIds.value]
    .flatMap((id) => session.runsOf(id).map((run) => `${run.id}:${run.status}`))
    .sort()
    .join(','),
);
watch(runSignature, () => void loader.refreshHead());
/** How far a run got: waiting, started or ended. */
const progressOf = (run: RunModel) => (run.finishedAtUtc ? 2 : run.startedAtUtc ? 1 : 0);
// That read may fail, be skipped or not reach far enough back, so a row the pool knows further on takes its state.
watch(
  () =>
    loader.rows.value.flatMap(({ item }) => {
      const known = item && session.runsOf(item.pipelineId).find((run) => run.id === item.id);
      return known && progressOf(known) > progressOf(item) ? [known] : [];
    }),
  (ahead) => ahead.forEach(loader.upsert),
);

const filters = computed(() => {
  const known = counts.value;
  const sections = (known?.pipelines ?? [])
    .filter((pipeline) => pipeline.all > 0 || pipeline.pipelineId === filter.value)
    .map((pipeline) => ({
      value: pipeline.pipelineId,
      label: session.sectionLabel(pipeline.pipelineId),
      icon: sectionGlyphOf(session.sectionParts(pipeline.pipelineId).name),
      count: pipeline.all,
    }));
  return [
    { value: RunsFilter.All, label: 'All', count: known?.all, icon: Glyph.All },
    { value: RunsFilter.Attention, label: 'Needs attention', count: known?.needsAttention, icon: Glyph.Attention },
    ...sections,
  ];
});
/** The one pill chosen, as the pill group holds it. */
const filterModel = computed({
  get: () => [filter.value] as readonly string[],
  set: (values: readonly string[]) => (filter.value = values[0] ?? RunsFilter.All),
});
/** The pause the server reports for the source: until when and why while it lasts, else only that it is paused. */
function pauseParts(): RunCountPart[] {
  const { pausedUntil, pauseReasonType } = props.source.health;
  if (!pausedUntil || !(Date.parse(pausedUntil) > consoleNow().getTime())) return [{ text: 'paused' }];
  const until = { text: `paused until ${whenOf(pausedUntil)}` };
  return pauseReasonType ? [until, { text: outcomeWords(pauseReasonType).toLowerCase() }] : [until];
}
/** What a run found: its state while waiting or working, else its counts, failed items and why it stopped. */
function foundOf(run: RunModel): RunCountPart[] {
  // A run an unavailable source left behind neither waits for its turn or the provider, nor reads.
  if (!props.source.isAvailable && run.status === RunStatus.Paused) return pauseParts();
  if (!props.source.isAvailable && (run.status === RunStatus.Queued || run.status === RunStatus.Running))
    return [{ text: contentSourceStateLabel(props.source).toLowerCase() }];
  if (run.status === RunStatus.Queued) return [{ text: 'waiting to start' }];
  if (run.status === RunStatus.Running) return [{ text: 'reading the source' }];
  if (run.status === RunStatus.Paused) return [{ text: 'waiting for the provider' }];
  return runCountParts(run, true);
}
const rows = computed(() =>
  loader.rows.value.map((row) => {
    const found = row.item ? foundOf(row.item) : [];
    return {
      ...row,
      problem: row.item ? runProblem(row.item) : undefined,
      found,
      foundText: found.map((part) => part.text).join(' · '),
      when: row.item
        ? [
            dateTimeOf(row.item.finishedAtUtc ?? row.item.queuedAtUtc),
            tookWords(row.item.startedAtUtc, row.item.finishedAtUtc),
          ]
            .filter(Boolean)
            .join(' · ')
        : '',
    };
  }),
);
/** The runs the chip matches, as the read counts them. */
const matchedRuns = computed(() => loader.total.value ?? 0);
/** Every run of the source, from the server's chip counts. */
const allRuns = computed(() => Math.max(counts.value?.all ?? matchedRuns.value, matchedRuns.value));
/** The count is pending until both counts land, while a chip's first page loads, and after a failed read. */
const countingRuns = computed(
  () => loader.total.value === undefined || !counts.value || !LoadMoreStateExtensions.isSettled(loader.state.value),
);
</script>

<template>
  <div class="@container/filters flex min-w-0 flex-col gap-4">
    <div
      class="flex flex-col gap-4"
      :class="contentSourceFilterBarClass"
      v-bind="{ [ContentSourceFilterBarAttribute]: '' }"
    >
      <div class="flex flex-wrap items-center gap-x-3 gap-y-2 desktop:flex-nowrap">
        <div class="flex min-w-0 max-w-full">
          <ContentSourceFilterPills
            v-model="filterModel"
            label="Filter runs"
            :items="filters"
            :is-counting="!counts && loader.region.value.isFirstLoad"
            is-single
          />
        </div>
        <Tag
          v-if="dayRange"
          :variant="TagVariant.Brand"
          :size="Size.Lg"
          :shape="TagShape.Pill"
          class="shrink-0"
          :close-label="`Show every day, not only ${utcDayOf(props.day!, true)}`"
          v-bind="{ 'data-activity-day': props.day }"
          @close="clearDay"
        >
          <PillIcon :name="Glyph.Event" :size="13" />
          {{ utcDayOf(props.day!, true) }}
        </Tag>
        <div class="ms-auto flex shrink-0 items-center">
          <FilterSummary
            :matched="matchedRuns"
            :total="allRuns"
            :is-filtered="isFiltered"
            :is-counting="countingRuns"
            :labels="contentSourceFilterSummaryLabels"
            :has-filters="false"
            @clear="clearAll"
          >
            <template #actions>
              <Tooltip content="Refresh runs">
                <Button
                  :variant="ButtonVariant.Ghost"
                  :tone="Tone.Neutral"
                  :size="Size.Sm"
                  :shape="ButtonShape.Circle"
                  aria-label="Refresh runs"
                  :is-disabled="refreshing"
                  :aria-busy="refreshing || undefined"
                  @click="refresh"
                >
                  <Icon :icon="RefreshCw" :size="16" :class="refreshing && 'animate-spin motion-reduce:animate-none'" />
                </Button>
              </Tooltip>
            </template>
          </FilterSummary>
        </div>
      </div>
    </div>
    <WorkerOffNotice />
    <DataRegion
      v-bind="loader.region.value"
      :empty-title="isFiltered ? 'No run matches' : 'No collections yet'"
      :empty-description="isFiltered ? undefined : 'They appear here as soon as one is queued.'"
      unavailable-title="Could not load runs"
      @retry="refresh"
    >
      <NewItemsButton
        :loader="loader"
        :label="(count: number) => `${count} new ${count === 1 ? 'run' : 'runs'}`"
        :class="contentSourceNewItemsClass"
      />
      <div class="@container rounded-2xl border border-border bg-card">
        <table
          ref="table"
          class="relative w-full text-sm @max-[46rem]:block @min-[46rem]:table-fixed"
          v-bind="{ 'data-touch-change': 'dense' }"
          role="table"
          aria-label="Runs"
          :aria-rowcount="loader.total.value === undefined ? undefined : loader.total.value + 1"
          :aria-busy="loader.listAttrs.value['aria-busy']"
        >
          <thead class="@max-[46rem]:sr-only" role="rowgroup">
            <tr class="border-b border-border text-left text-xs text-muted-foreground" aria-rowindex="1">
              <th class="w-[9rem] px-4 py-2.5 font-semibold">When</th>
              <th class="w-[30%] px-3 py-2.5 font-semibold">Section</th>
              <th class="w-[7rem] px-3 py-2.5 font-semibold">Result</th>
              <th class="px-3 py-2.5 pe-5 font-semibold">What it found</th>
            </tr>
          </thead>
          <tbody v-if="loader.window.value.paddingStart" aria-hidden="true" class="@max-[46rem]:block">
            <tr><td colspan="4" :style="{ height: `${loader.window.value.paddingStart}px` }"></td></tr>
          </tbody>
          <tbody
            v-for="{ item: run, index, key, problem, found, foundText, when } in rows"
            :key="key"
            class="border-b border-border last:border-b-0 @max-[46rem]:block"
            role="rowgroup"
            v-bind="loader.itemAttrs(index)"
          >
            <tr v-if="!run" class="@min-[46rem]:h-12" aria-hidden="true">
              <td colspan="4" class="px-4 py-3">
                <div class="h-4 w-full animate-pulse rounded bg-muted motion-reduce:animate-none"></div>
              </td>
            </tr>
            <template v-else>
              <tr
                class="align-middle @min-[46rem]:h-12 @max-[46rem]:grid @max-[46rem]:grid-cols-[minmax(0,1fr)_auto] @max-[46rem]:items-center @max-[46rem]:gap-x-3 @max-[46rem]:gap-y-1 @max-[46rem]:p-3"
                role="row"
                :aria-rowindex="index + 2"
              >
                <td
                  class="whitespace-nowrap @min-[46rem]:px-4 @max-[46rem]:text-xs @max-[46rem]:text-muted-foreground"
                  role="cell"
                >
                  <Tooltip :content="when" :open-delay="200">
                    <ConsoleLink
                      :to="{ kind: PlaceKind.Source, id: props.source.contentSourceId, run: run.id }"
                      class="inline-flex rounded-full font-medium text-primary underline-offset-2 hover:underline @max-[46rem]:min-h-11 @max-[46rem]:items-center"
                      :class="denseHitArea"
                      v-bind="{ 'aria-label': `Open ${runKindWords(run.type)} run audit` }"
                    >
                      <InertPill :variant="InertPillVariant.Outline">
                        <time :datetime="run.finishedAtUtc ?? run.queuedAtUtc">
                          {{ ageOf(run.finishedAtUtc ?? run.queuedAtUtc, undefined, true) }}
                        </time>
                      </InertPill>
                    </ConsoleLink>
                  </Tooltip>
                </td>
                <td
                  class="min-w-0 truncate overflow-visible @min-[46rem]:px-3 @max-[46rem]:order-3 @max-[46rem]:col-span-full"
                  role="cell"
                >
                  <Tooltip :content="session.sectionLabel(run.pipelineId)" :open-delay="200">
                    <ConsoleLink
                      :to="{ kind: PlaceKind.Pipeline, id: run.pipelineId }"
                      class="block rounded font-semibold hover:text-primary hover:underline"
                      :class="denseHitArea"
                    >
                      <span class="block truncate">{{ session.sectionLabel(run.pipelineId) }}</span>
                    </ConsoleLink>
                  </Tooltip>
                  <!-- The target is 24px high and grows downward only, clear of the link above; no text moves. -->
                  <Tooltip :content="workLabelOf(run.type)" :open-delay="200">
                    <span
                      class="relative z-[1] -mb-1 block w-fit max-w-full rounded pb-1 text-xs text-muted-foreground [--coarse-hit-gap-y:4px] pointer-coarse:after:mt-0.5"
                      :class="[CoarseHitArea.After, FocusRing.Flush]"
                      v-bind="{ tabindex: 0, 'data-run-stage': run.type }"
                    >
                      <span class="block truncate">
                        <template v-if="WorkInitials[run.type]">
                          <span aria-hidden="true">{{ WorkInitials[run.type] }}</span>
                          <span class="sr-only">{{ workLabelOf(run.type) }}</span>
                        </template>
                        <template v-else>{{ workLabelOf(run.type) }}</template>
                      </span>
                    </span>
                  </Tooltip>
                </td>
                <td class="@min-[46rem]:px-3 @max-[46rem]:order-2 @max-[46rem]:justify-self-end" role="cell">
                  <InertPill :variant="RunTones[run.status]" v-bind="{ 'data-run-status': run.status }">
                    {{ statusWords(run.status) }}
                  </InertPill>
                </td>
                <td
                  class="min-w-0 @min-[46rem]:px-3 @min-[46rem]:pe-5 @max-[46rem]:order-5 @max-[46rem]:col-span-full"
                  role="cell"
                >
                  <div class="flex min-w-0 items-center gap-2">
                    <button
                      v-if="problem?.sentence"
                      type="button"
                      class="inline-flex max-w-[60%] shrink-0 items-center gap-1.5 rounded py-1 text-start font-medium text-primary hover:underline"
                      :class="findingHitArea"
                      :aria-expanded="expanded === run.id"
                      :aria-controls="`run-detail-${run.id}`"
                      @click="expanded = expanded === run.id ? undefined : run.id"
                    >
                      <span class="truncate">{{ problem.label }}</span>
                      <span aria-hidden="true" :class="expanded === run.id ? 'rotate-90' : ''">›</span>
                    </button>
                    <span v-else-if="problem" class="max-w-[60%] shrink-0 truncate font-medium">
                      {{ problem.label }}
                    </span>
                    <Tooltip :content="foundText" :open-delay="200">
                      <span
                        tabindex="0"
                        class="block min-w-0 flex-1 rounded"
                        :class="[findingHitArea, FocusRing.Flush]"
                        v-bind="{ 'data-run-found': '' }"
                      >
                        <span class="block truncate">
                          <template v-for="(part, at) in found" :key="at">
                            <template v-if="at">·</template>
                            <span
                              :class="part.isFailure && 'font-medium text-destructive'"
                              v-bind="part.isFailure ? { 'data-run-failed': '' } : {}"
                            >
                              {{ part.text }}
                            </span>
                          </template>
                        </span>
                      </span>
                    </Tooltip>
                  </div>
                </td>
              </tr>
              <tr
                v-if="problem?.sentence"
                v-show="expanded === run.id"
                class="border-t border-border bg-muted/40 @max-[46rem]:block"
                role="row"
              >
                <td :id="`run-detail-${run.id}`" colspan="4" class="px-4 py-3 @max-[46rem]:block" role="cell">
                  <p class="flex flex-wrap items-baseline gap-x-2 gap-y-1 text-sm" v-bind="{ 'data-run-problem': '' }">
                    <span class="font-semibold" v-bind="{ 'data-problem-label': '' }">{{ problem.label }}</span>
                    <span class="min-w-0 wrap-anywhere text-muted-foreground" v-bind="{ 'data-problem-sentence': '' }">
                      {{ problem.sentence }}
                    </span>
                  </p>
                </td>
              </tr>
            </template>
          </tbody>
          <tbody v-if="loader.window.value.paddingEnd" aria-hidden="true" class="@max-[46rem]:block">
            <tr><td colspan="4" :style="{ height: `${loader.window.value.paddingEnd}px` }"></td></tr>
          </tbody>
        </table>
      </div>
      <LoadMoreButton
        :loader="loader"
        label="Show older runs"
        :announce-loaded="
          (added: number, loaded: number, total?: number) =>
            total === undefined ? `${added} older runs loaded` : `${added} older runs loaded, ${loaded} of ${total}`
        "
        :announce-end="(loaded: number) => `All ${loaded} runs loaded`"
      />
    </DataRegion>
  </div>
</template>
