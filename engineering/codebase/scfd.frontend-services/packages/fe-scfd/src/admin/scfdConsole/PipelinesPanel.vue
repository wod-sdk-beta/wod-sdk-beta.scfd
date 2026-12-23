<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed, ref } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { FilterSummary, SearchInput, SearchInputShape } from '@wod-sdk-beta/fe/presentation/forms';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { CoarseHitArea, Size, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { type RunModel, PipelineStatus } from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import RunFacts from './RunFacts.vue';
import ContentSourceStatePill from './ContentSourceStatePill.vue';
import { contentSourceUnavailableReason } from './ContentSourcePresentation';
import { useScfdConsole } from './ScfdConsole';

import ContentSourceFilterPills from './ContentSourceFilterPills.vue';
import { isFailedRun } from './ConsoleFormat';

import { activeRun, runKindWords, RunTones, StageOrder, WorkInitials, WorkLabels } from './PipelineActivity';

import { autoOffWords, nextAutomaticSchedule } from './PipelineSchedule';

import { contentSourceFilterSummaryLabels } from './ContentSourceHeadStyles';

import { agoOf, clockOf, dateTimeOf, shortAgeOf, statusWords } from './ContentSourceWords';
import { ReadState } from './ReadState';

import { Glyph } from './PostGlyphs';

import { PipelinesFilter } from './PipelinesFilter';

import { PlaceKind } from './PlaceKind';

/** Every section of the open workspace, one row each: a chip per stage, then the Last run cell. */
defineOptions({ name: 'PipelinesPanel' });
const session = useScfdConsole();
const search = ref('');
const filter = ref<PipelinesFilter>(PipelinesFilter.All);
const retrying = ref(new Set<string>());
const canRead = computed(() => session.can('pipelines:read'));

/** When a run last moved: its end, else its start, else its queueing. @internal */
const movedAt = (run: RunModel) => run.finishedAtUtc ?? run.startedAtUtc ?? run.queuedAtUtc;

const pipelines = computed(() => {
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
          name: `Open ${WorkLabels[kind]} pipeline for ${label}${run ? `: ${statusWords(run.status)} ${agoOf(at)}` : ''}`,
          hint: run ? `${WorkLabels[kind]} · ${statusWords(run.status)} · ${dateTimeOf(at)}` : WorkLabels[kind],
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
        read: session.runStateOf(pipeline.id),
        attention:
          !unavailable &&
          ([runs[0], ...stages.map((stage) => stage.run)].some((run) => !!run && isFailedRun(run)) ||
            !!pipeline.autoOff),
        autoOff: pipeline.autoOff ? { ...autoOffWords(pipeline.autoOff), runId: pipeline.autoOff.runId } : undefined,
        state: pipeline.status === PipelineStatus.Active ? undefined : pipeline.status,
        next:
          !unavailable && pipeline.status === PipelineStatus.Active
            ? nextAutomaticSchedule(pipeline.schedules)
            : undefined,
      };
    })
    .sort(
      (a, b) =>
        Number(b.inFlight) - Number(a.inFlight) ||
        Number(b.attention) - Number(a.attention) ||
        a.source.localeCompare(b.source) ||
        a.label.localeCompare(b.label),
    );
});

const filters = computed(() => [
  { value: PipelinesFilter.All, label: 'All', count: pipelines.value.length, icon: Glyph.All },
  {
    value: PipelinesFilter.Active,
    label: 'In flight',
    count: pipelines.value.filter((row) => row.inFlight).length,
    icon: Glyph.History,
  },
  {
    value: PipelinesFilter.Attention,
    label: 'Needs attention',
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
  const query = search.value.trim().toLocaleLowerCase();
  return pipelines.value.filter(
    (row) =>
      (filter.value !== PipelinesFilter.Active || row.inFlight) &&
      (filter.value !== PipelinesFilter.Attention || row.attention) &&
      `${row.source} ${row.label} ${row.pipeline.name ?? ''}`.toLocaleLowerCase().includes(query),
  );
});
const isFiltered = computed(() => search.value.trim() !== '' || filter.value !== PipelinesFilter.All);

/** Empties the search and goes back to every section. */
function clearAll() {
  search.value = '';
  filter.value = PipelinesFilter.All;
}

/** Reads one section's run history again; the button stays off while that read runs. */
async function retry(pipelineId: string) {
  retrying.value = new Set([...retrying.value, pipelineId]);
  try {
    await session.retryRuns([pipelineId]);
  } finally {
    const next = new Set(retrying.value);
    next.delete(pipelineId);
    retrying.value = next;
  }
}
</script>

<template>
  <section class="@container/filters grid min-w-0 gap-4" aria-label="Pipelines">
    <p v-if="!canRead" class="text-sm text-muted-foreground">This session cannot read pipelines.</p>
    <p v-else-if="!session.loaded.value" class="text-sm text-muted-foreground" role="status">Loading pipelines…</p>
    <p v-else-if="!pipelines.length" class="text-sm text-muted-foreground">
      This workspace has no registered pipelines.
    </p>
    <template v-else>
      <div class="flex min-w-0 flex-wrap items-center gap-2.5" v-bind="{ 'data-pipelines-filters': '' }">
        <div class="min-w-[min(100%,12rem)] flex-1">
          <SearchInput
            v-model="search"
            :shape="SearchInputShape.Pill"
            placeholder="Search sources and sections"
            v-bind="{ 'aria-label': 'Search pipelines' }"
            is-clearable
          />
        </div>
        <div class="min-w-0 max-w-full">
          <ContentSourceFilterPills v-model="filterModel" label="Filter sections" :items="filters" is-single />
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
        No pipelines match these filters.
      </p>
      <div v-else class="overflow-hidden rounded-2xl border border-border bg-card">
        <table class="w-full table-fixed text-left text-sm">
          <thead class="border-b border-border bg-muted/40 text-muted-foreground">
            <tr>
              <th scope="col" class="w-[46%] px-4 py-3 font-medium sm:w-[38%] sm:px-5">Section and pipelines</th>
              <th scope="col" class="px-4 py-3 font-medium sm:px-5">Last run</th>
              <th scope="col" class="hidden w-[22%] px-5 py-3 font-medium md:table-cell">Next run</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-border">
            <tr
              v-for="row in visible"
              :key="row.pipeline.id"
              class="align-top hover:bg-muted/30"
              v-bind="{ 'data-pipeline-row': row.pipeline.id }"
            >
              <td class="px-4 py-3 sm:px-5">
                <ConsoleLink
                  :to="{ kind: PlaceKind.Pipeline, id: row.pipeline.id }"
                  class="break-words text-sm font-semibold text-foreground hover:text-primary hover:underline"
                  :class="['relative', CoarseHitArea.After]"
                >
                  {{ row.label }}
                </ConsoleLink>
                <div class="mt-0.5 break-words text-muted-foreground">{{ row.source }}</div>
                <div class="mt-2 flex flex-wrap gap-1.5">
                  <Tooltip v-for="stage in row.stages" :key="stage.kind" :content="stage.hint" :open-delay="200">
                    <ConsoleLink
                      :to="{ kind: PlaceKind.Pipeline, id: row.pipeline.id, stage: stage.kind }"
                      v-bind="{ 'aria-label': stage.name, 'data-stage-chip': stage.kind }"
                      class="inline-flex max-w-full rounded-full hover:opacity-80"
                      :class="['relative', CoarseHitArea.After]"
                    >
                      <InertPill
                        :variant="stage.run ? RunTones[stage.run.status] : InertPillVariant.Dashed"
                        is-wrapping
                      >
                        {{ runKindWords(stage.kind, true) }}
                        <span v-if="stage.at" class="font-normal">· {{ shortAgeOf(stage.at) }}</span>
                      </InertPill>
                    </ConsoleLink>
                  </Tooltip>
                </div>
              </td>
              <td class="px-4 py-3 sm:px-5">
                <div class="grid min-w-0 gap-1.5">
                  <div
                    v-if="row.unavailable || row.state || row.read === ReadState.Stale"
                    class="flex flex-wrap gap-1.5"
                  >
                    <ContentSourceStatePill v-if="row.unavailable" :source="row.unavailable" />
                    <InertPill v-if="row.state" v-bind="{ 'data-pipeline-state': row.pipeline.status }">
                      {{ row.state }}
                    </InertPill>
                    <InertPill
                      v-if="row.read === ReadState.Stale"
                      :variant="InertPillVariant.Warning"
                      v-bind="{
                        title: 'The latest read of these runs failed; the last ones read stay.',
                        'data-runs-stale': '',
                      }"
                    >
                      stale
                    </InertPill>
                  </div>
                  <div v-if="row.active">
                    <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
                      <Tooltip :content="WorkLabels[row.active.type]" :open-delay="200">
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
                            <span class="sr-only">{{ WorkLabels[row.active.type] }}</span>
                          </template>
                          <template v-else>{{ WorkLabels[row.active.type] }}</template>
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
                        v-bind="{ 'aria-label': `Open the run that turned ${row.label} off` }"
                        class="text-primary hover:underline"
                        :class="['relative', CoarseHitArea.After]"
                      >
                        the run
                      </ConsoleLink>
                    </p>
                  </div>
                  <div v-if="row.read === ReadState.Loading" class="py-0.5" v-bind="{ 'data-runs-loading': '' }">
                    <span
                      class="block h-4 w-32 max-w-full animate-pulse rounded bg-muted motion-reduce:animate-none"
                      aria-hidden="true"
                    ></span>
                    <span class="sr-only">Loading runs…</span>
                  </div>
                  <div
                    v-else-if="row.read === ReadState.Unavailable"
                    class="flex flex-wrap items-center gap-2"
                    v-bind="{ 'data-runs-unavailable': '' }"
                  >
                    <span class="text-muted-foreground">Runs could not be read</span>
                    <Button
                      :size="Size.Sm"
                      :variant="ButtonVariant.Outline"
                      :is-disabled="retrying.has(row.pipeline.id)"
                      v-bind="{ 'aria-label': `Retry the runs of ${row.label}` }"
                      @click="retry(row.pipeline.id)"
                    >
                      Retry
                    </Button>
                  </div>
                  <span v-else-if="!row.hasRuns" class="text-muted-foreground">No runs yet</span>
                  <span v-else-if="!row.active && !row.autoOff && !row.state" class="text-muted-foreground">
                    Nothing in flight
                  </span>
                </div>
              </td>
              <td class="hidden px-5 py-3 md:table-cell">
                <div v-if="row.next" class="font-medium">
                  <Tooltip :content="WorkLabels[row.next.type]" :open-delay="200">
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
                        <span class="sr-only">{{ WorkLabels[row.next.type] }}</span>
                      </template>
                      <template v-else>{{ WorkLabels[row.next.type] }}</template>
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
