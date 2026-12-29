<script setup lang="ts">
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed, ref } from 'vue';
import { FilterSummary, SearchInput, SearchInputShape } from '@wod-sdk-beta/fe/presentation/forms';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { CoarseHitArea, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { type RunModel, PipelineStatus, RunStatus, ScfdScopeConstants } from '../../contracts';

import { wordsOfCode } from './CodeWords';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import ConsoleLink from './ConsoleLink.vue';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import RunFacts from './RunFacts.vue';
import ContentSourceStatePill from './ContentSourceStatePill.vue';
import { contentSourceUnavailableReason } from './ContentSourcePresentation';
import { useScfdConsole } from './ScfdConsole';
import { useConsoleAddress } from './UseConsoleAddress';

import ContentSourceFilterPills from './ContentSourceFilterPills.vue';
import { activeRun, isFailedRun } from './ConsoleFormat';

import { runKindWords, RunMarks, RunTones, StageOrder, WorkInitials, workLabelOf } from './PipelineActivity';

import { autoOffWords, nextAutomaticSchedule } from './PipelineSchedule';

import { contentSourceFilterSummaryLabels } from './ContentSourceHeadStyles';

import { agoOf, clockOf, dateTimeOf, shortAgeOf } from './DateWords';
import { statusWords } from './RunWords';
import { ReadState } from './ReadState';

import { Glyph } from './PostGlyphs';

import { PipelinesFilter } from './PipelinesFilter';
import { useTextFilterAddress } from '../../to-extract/router/hooks/UseFilterAddress';

import { PlaceKind } from './PlaceKind';

/** Every section of the open workspace, one row each: a chip per stage, then the Last run cell. */
defineOptions({ name: 'PipelinesPanel' });
const session = useScfdConsole();
const texts = computed(() => consoleTexts().pipelines);
const search = ref('');
const filter = ref<PipelinesFilter>(PipelinesFilter.All);
useTextFilterAddress(
  {
    q: { state: search, unset: '' },
    filter: { state: filter, unset: PipelinesFilter.All, choices: Object.values(PipelinesFilter) },
  },
  useConsoleAddress(),
);
const canRead = computed(() => session.can(ScfdScopeConstants.pipelinesRead));
const { pipelineState, runsState } = session;

/** When a run last moved: its end, else its start, else its queueing. @internal */
const movedAt = (run: RunModel) => run.finishedAtUtc ?? run.startedAtUtc ?? run.queuedAtUtc;

const pipelines = computed(() => {
  const words = texts.value.list;
  const locale = consoleLocale();
  const byPipeline = new Map<string, RunModel[]>();
  for (const run of session.runs.value) {
    const rows = byPipeline.get(run.pipelineId);
    if (rows) rows.push(run);
    else byPipeline.set(run.pipelineId, [run]);
  }
  return session.pipelines.value
    .map((pipeline) => {
      const runs = byPipeline.get(pipeline.id) ?? [];
      const active = activeRun(runs);
      const overview = session.overviewOf(pipeline.contentSourceId);
      /** The source, only when this host cannot run it: the row then counts as neither in flight nor failing. */
      const unavailable = contentSourceUnavailableReason(overview) ? overview : undefined;
      const label = session.pipelineLabel(pipeline);
      const stages = StageOrder.map((kind) => {
        const run = runs.find((item) => item.type === kind);
        const at = run ? movedAt(run) : undefined;
        return {
          kind,
          run,
          at,
          mark: run && RunMarks[run.status],
          name: run
            ? words.openStageRan(workLabelOf(kind), label, statusWords(run.status), agoOf(at))
            : words.openStage(workLabelOf(kind), label),
          hint: run ? `${workLabelOf(kind)} · ${statusWords(run.status)} · ${dateTimeOf(at)}` : workLabelOf(kind),
        };
      });
      return {
        pipeline,
        source: session.sourceName(pipeline.contentSourceId),
        label,
        active,
        unavailable,
        inFlight: !unavailable && !!active,
        stages,
        hasRuns: runs.length > 0,
        attention:
          !unavailable &&
          ([runs[0], ...stages.map((stage) => stage.run)].some((run) => !!run && isFailedRun(run)) ||
            !!pipeline.autoOff),
        autoOff: pipeline.autoOff ? { ...autoOffWords(pipeline.autoOff), runId: pipeline.autoOff.runId } : undefined,
        state: pipeline.status === PipelineStatus.Active ? undefined : pipeline.status,
        // A stored due time promises a run only once the overview says this host can run the source.
        next:
          overview?.isAvailable && pipeline.status === PipelineStatus.Active
            ? nextAutomaticSchedule(pipeline.schedules)
            : undefined,
      };
    })
    .sort(
      (a, b) =>
        Number(b.inFlight) - Number(a.inFlight) ||
        Number(b.attention) - Number(a.attention) ||
        a.source.localeCompare(b.source, locale) ||
        a.label.localeCompare(b.label, locale),
    );
});

const filters = computed(() => [
  { value: PipelinesFilter.All, label: texts.value.list.all, count: pipelines.value.length, icon: Glyph.All },
  {
    value: PipelinesFilter.Active,
    label: texts.value.list.inFlight,
    count: pipelines.value.filter((row) => row.inFlight).length,
    icon: Glyph.History,
  },
  {
    value: PipelinesFilter.Attention,
    label: texts.value.list.needsAttention,
    count: pipelines.value.filter((row) => row.attention).length,
    icon: Glyph.Attention,
  },
]);
const filterModel = computed({
  get: () => [filter.value] as readonly string[],
  set: (values) => {
    const value = values[0];
    filter.value =
      value === PipelinesFilter.Active || value === PipelinesFilter.Attention ? value : PipelinesFilter.All;
  },
});

const visible = computed(() => {
  const locale = consoleLocale();
  const query = search.value.trim().toLocaleLowerCase(locale);
  return pipelines.value.filter(
    (row) =>
      (filter.value !== PipelinesFilter.Active || row.inFlight) &&
      (filter.value !== PipelinesFilter.Attention || row.attention) &&
      `${row.source} ${row.label} ${row.pipeline.name ?? ''}`.toLocaleLowerCase(locale).includes(query),
  );
});
const isFiltered = computed(() => search.value.trim() !== '' || filter.value !== PipelinesFilter.All);

/** Empties the search and goes back to every section. */
function clearAll() {
  search.value = '';
  filter.value = PipelinesFilter.All;
}
</script>

<template>
  <section class="@container/filters grid min-w-0 gap-4" :aria-label="texts.title">
    <p v-if="!canRead" class="text-sm text-muted-foreground">{{ texts.noAccess }}</p>
    <p v-else-if="pipelineState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
      {{ texts.loading }}
    </p>
    <template v-else>
      <ReadFailure :what="texts.read.pipelines" :state="pipelineState" :retry="session.refresh" />
      <p v-if="isReadKnown(pipelineState) && !pipelines.length" class="text-sm text-muted-foreground">
        {{ texts.list.none }}
      </p>
    </template>
    <template v-if="canRead && pipelines.length">
      <ReadFailure
        :what="texts.read.runs"
        :state="runsState"
        :retry="session.retryRuns"
        v-bind="{ 'data-runs-failed': '' }"
      />
      <div class="flex min-w-0 flex-wrap items-center gap-2.5" v-bind="{ 'data-pipelines-filters': '' }">
        <div class="min-w-[min(100%,12rem)] flex-1">
          <SearchInput
            v-model="search"
            :shape="SearchInputShape.Pill"
            :placeholder="texts.list.searchPlaceholder"
            v-bind="{ 'aria-label': texts.list.search }"
            is-clearable
          />
        </div>
        <div class="min-w-0 max-w-full">
          <ContentSourceFilterPills v-model="filterModel" :label="texts.list.filter" :items="filters" is-single />
        </div>
        <div class="ms-auto flex shrink-0 items-center">
          <FilterSummary
            :matched="visible.length"
            :total="pipelines.length"
            :is-filtered="isFiltered"
            :labels="contentSourceFilterSummaryLabels"
            :has-filters="false"
            @clear="clearAll"
          />
        </div>
      </div>
      <p v-if="!visible.length" class="text-sm text-muted-foreground" role="status">
        {{ texts.list.noMatch }}
      </p>
      <div v-else class="overflow-hidden rounded-2xl border border-border bg-card">
        <table class="w-full table-fixed text-left text-sm">
          <thead class="border-b border-border bg-muted/40 text-muted-foreground">
            <tr>
              <th scope="col" class="w-1/2 py-3 ps-4 pe-2 font-medium sm:w-[38%] sm:px-5">
                {{ texts.list.sectionColumn }}
              </th>
              <th scope="col" class="px-4 py-3 font-medium sm:px-5">{{ texts.list.lastRunColumn }}</th>
              <th scope="col" class="hidden w-[22%] px-5 py-3 font-medium md:table-cell">
                {{ texts.list.nextRunColumn }}
              </th>
            </tr>
          </thead>
          <tbody class="divide-y divide-border">
            <tr
              v-for="row in visible"
              :key="row.pipeline.id"
              class="align-top hover:bg-muted/30"
              v-bind="{ 'data-pipeline-row': row.pipeline.id }"
            >
              <td class="py-3 ps-4 pe-2 sm:px-5">
                <ConsoleLink
                  :to="{ kind: PlaceKind.Pipeline, id: row.pipeline.id }"
                  class="break-words text-sm font-semibold text-foreground hover:text-primary hover:underline"
                  :class="['relative', CoarseHitArea.After]"
                >
                  {{ row.label }}
                </ConsoleLink>
                <div class="mt-0.5 break-words text-muted-foreground">{{ row.source }}</div>
                <div
                  class="mt-2 flex flex-wrap gap-1.5 [--coarse-hit-gap:6px]"
                  v-bind="{ 'data-touch-change': 'dense' }"
                >
                  <Tooltip v-for="stage in row.stages" :key="stage.kind" :content="stage.hint" :open-delay="200">
                    <ConsoleLink
                      :to="{ kind: PlaceKind.Pipeline, id: row.pipeline.id, stage: stage.kind }"
                      v-bind="{ 'aria-label': stage.name, 'data-stage-chip': stage.kind }"
                      class="inline-flex max-w-full rounded-full hover:opacity-80"
                      :class="['relative', CoarseHitArea.After]"
                    >
                      <!-- The pill looks for its leading slot once, so a chip that gains a mark is a new pill. -->
                      <InertPill
                        :key="String(!!stage.mark)"
                        :variant="stage.run ? RunTones[stage.run.status] : InertPillVariant.Dashed"
                        :is-spinning="stage.run?.status === RunStatus.Running"
                        is-wrapping
                      >
                        <template v-if="stage.mark" #leading><Icon :icon="stage.mark" :size="12" /></template>
                        {{ runKindWords(stage.kind, true) }}
                        <span v-if="stage.at" class="font-normal whitespace-nowrap">· {{ shortAgeOf(stage.at) }}</span>
                      </InertPill>
                    </ConsoleLink>
                  </Tooltip>
                </div>
              </td>
              <td class="px-4 py-3 sm:px-5">
                <div class="grid min-w-0 gap-1.5">
                  <div v-if="row.unavailable || row.state" class="flex flex-wrap gap-1.5">
                    <ContentSourceStatePill v-if="row.unavailable" :source="row.unavailable" />
                    <InertPill v-if="row.state" v-bind="{ 'data-pipeline-state': row.pipeline.status }">
                      {{ wordsOfCode(texts.statuses, row.state) }}
                    </InertPill>
                  </div>
                  <div v-if="row.active">
                    <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
                      <Tooltip :content="workLabelOf(row.active.type)" :open-delay="200">
                        <span
                          class="relative rounded font-medium"
                          :class="[CoarseHitArea.After, FocusRing.Default]"
                          v-bind="{
                            tabindex: 0,
                            'data-run-stage': row.active.type,
                          }"
                        >
                          <template v-if="WorkInitials[row.active.type]">
                            <span aria-hidden="true">{{ WorkInitials[row.active.type] }}</span>
                            <span class="sr-only">{{ workLabelOf(row.active.type) }}</span>
                          </template>
                          <template v-else>{{ workLabelOf(row.active.type) }}</template>
                        </span>
                      </Tooltip>
                      <InertPill :variant="RunTones[row.active.status]">
                        {{ statusWords(row.active.status) }}
                      </InertPill>
                    </div>
                    <RunFacts
                      class="mt-1"
                      :run="row.active"
                      :to="{ kind: PlaceKind.Pipeline, id: row.pipeline.id, run: row.active.id }"
                      compact
                    />
                  </div>
                  <div v-if="row.autoOff" class="text-xs" v-bind="{ 'data-auto-off': '' }">
                    <p class="font-medium text-warning-soft-foreground">{{ row.autoOff.words }}</p>
                    <p class="break-words text-muted-foreground">
                      {{ row.autoOff.detail }} ·
                      <ConsoleLink
                        :to="{ kind: PlaceKind.Pipeline, id: row.pipeline.id, run: row.autoOff.runId }"
                        v-bind="{ 'aria-label': texts.list.openTurnedOffRun(row.label) }"
                        class="text-primary hover:underline"
                        :class="['relative', CoarseHitArea.After]"
                      >
                        {{ texts.theRun }}
                      </ConsoleLink>
                    </p>
                  </div>
                  <div v-if="runsState === ReadState.Loading" class="py-0.5" v-bind="{ 'data-runs-loading': '' }">
                    <span
                      class="block h-4 w-32 max-w-full animate-pulse rounded bg-muted motion-reduce:animate-none"
                      aria-hidden="true"
                    ></span>
                    <span class="sr-only">{{ texts.loadingRuns }}</span>
                  </div>
                  <span v-else-if="runsState === ReadState.Unavailable" class="text-muted-foreground">—</span>
                  <span v-else-if="!row.hasRuns" class="text-muted-foreground">{{ texts.list.noRuns }}</span>
                  <span v-else-if="!row.active && !row.autoOff && !row.state" class="text-muted-foreground">
                    {{ texts.list.idle }}
                  </span>
                </div>
              </td>
              <td class="hidden px-5 py-3 md:table-cell">
                <div v-if="row.next" class="font-medium">
                  <Tooltip :content="workLabelOf(row.next.type)" :open-delay="200">
                    <span
                      class="relative rounded"
                      :class="[CoarseHitArea.After, FocusRing.Default]"
                      v-bind="{
                        tabindex: 0,
                        'data-next-stage': row.next.type,
                      }"
                    >
                      <template v-if="WorkInitials[row.next.type]">
                        <span aria-hidden="true">{{ WorkInitials[row.next.type] }}</span>
                        <span class="sr-only">{{ workLabelOf(row.next.type) }}</span>
                      </template>
                      <template v-else>{{ workLabelOf(row.next.type) }}</template>
                    </span>
                  </Tooltip>
                  · {{ clockOf(row.next.nextDueAtUtc) }}
                </div>
                <div v-else class="text-muted-foreground">—</div>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </template>
  </section>
</template>
