<script setup lang="ts">
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import ConsoleLink from './ConsoleLink.vue';
import type { RunModel, SourceOverviewModel } from '../../contracts';
import FilterToggleGroup from './FilterToggleGroup.vue';
import HarvestPill from './HarvestPill.vue';
import WorkerOffNotice from './WorkerOffNotice.vue';
import { isFailedRun } from './ConsoleFormat';
import { useHarvestConsole } from './HarvestConsole';
import { sectionGlyphOf } from './PostGlyphs';
import { ageOf, dateTimeOf, runFoundWords, runKindWords, runProblem, statusWords } from './SourceWords';
import { touchLineClass, touchLinkClass } from './TouchStyles';

/**
 * A source's runs, newest first: when, which section, what ran, how it ended and what it found. A failure's kind is a
 * small label and its message its own sentence. Chips narrow the list to the runs that need attention or one section.
 */
defineOptions({ name: 'SourceActivityTab' });
const props = defineProps<{ source: SourceOverviewModel }>();
const session = useHarvestConsole();
const filter = ref<string | null>('all');
const expanded = ref<string>();
const older = shallowRef<Readonly<Record<string, readonly RunModel[]>>>({});
const exhausted = shallowRef<ReadonlySet<string>>(new Set());
const readingOlder = ref(false);
const olderUnavailable = ref(false);
const RunPageSize = 50;
let olderRequest: AbortController | undefined;

const pipelineIds = computed(
  () =>
    new Set([
      ...props.source.sections.map((section) => section.pipelineId),
      ...session.pipelines.value.filter((item) => item.sourceId === props.source.sourceId).map((item) => item.id),
    ]),
);
const states = computed(() => [...pipelineIds.value].map((id) => session.runStateOf(id)));
const loading = computed(() => states.value.some((state) => state === 'loading'));
const unavailable = computed(() => states.value.some((state) => state === 'unavailable'));
const stale = computed(() => states.value.some((state) => state === 'stale'));
const runs = computed(() => {
  const byId = new Map<string, RunModel>();
  for (const id of pipelineIds.value) {
    for (const run of older.value[id] ?? []) byId.set(run.id, run);
    for (const run of session.runsOf(id)) byId.set(run.id, run);
  }
  return [...byId.values()].sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || b.id.localeCompare(a.id));
});
const nextPages = computed(() =>
  [...pipelineIds.value].flatMap((id) => {
    if (exhausted.value.has(id) || session.runsOf(id).length < RunPageSize) return [];
    if (filter.value && filter.value !== 'all' && filter.value !== 'attention' && filter.value !== id) return [];
    const before = (older.value[id] ?? session.runsOf(id)).at(-1)?.id;
    return before ? [{ id, before }] : [];
  }),
);
const sections = computed(() =>
  [...new Set(runs.value.map((run) => run.pipelineId))].map((id) => ({
    key: id,
    label: session.sectionLabel(id),
    icon: sectionGlyphOf(session.sectionParts(id).name),
    count: runs.value.filter((run) => run.pipelineId === id).length,
  })),
);
const attention = computed(() => runs.value.filter(isFailedRun));
const filters = computed(() => [
  { key: 'all', label: 'All', count: runs.value.length, icon: 'all' as const },
  { key: 'attention', label: 'Needs attention', count: attention.value.length, icon: 'attention' as const },
  ...sections.value,
]);
const shown = computed(() =>
  !filter.value || filter.value === 'all'
    ? runs.value
    : filter.value === 'attention'
      ? attention.value
      : runs.value.filter((run) => run.pipelineId === filter.value),
);
const rows = computed(() => shown.value.map((run) => ({ run, problem: runProblem(run), found: runFoundWords(run) })));

// Getters only: the client's shallow ref would make every overview refresh drop the older runs read so far.
watch([() => props.source.sourceId, () => session.client.value, () => session.containerId.value], () => {
  olderRequest?.abort();
  readingOlder.value = false;
  olderUnavailable.value = false;
  older.value = {};
  exhausted.value = new Set();
});
onScopeDispose(() => olderRequest?.abort());

async function loadOlder() {
  const client = session.client.value;
  const listOlderRuns = client?.listOlderRuns?.bind(client);
  if (!listOlderRuns || readingOlder.value) return;
  const controller = new AbortController();
  olderRequest = controller;
  readingOlder.value = true;
  olderUnavailable.value = false;
  const pages = nextPages.value;
  const snapshots = pages.map(({ id }) => runs.value.filter((run) => run.pipelineId === id));
  const results = await Promise.allSettled(pages.map(({ id, before }) => listOlderRuns(id, before, controller.signal)));
  if (controller.signal.aborted) return;
  const accumulated = { ...older.value };
  const ended = new Set(exhausted.value);
  for (const [index, result] of results.entries()) {
    const { id } = pages[index]!;
    if (result.status === 'rejected' || !result.value.ok) {
      olderUnavailable.value = true;
      continue;
    }
    const known = new Map(snapshots[index]!.map((run) => [run.id, run]));
    const extra = result.value.value.filter((run) => run.pipelineId === id && !known.has(run.id));
    accumulated[id] = [...known.values(), ...extra];
    if (extra.length < RunPageSize) ended.add(id);
  }
  older.value = accumulated;
  exhausted.value = ended;
  olderRequest = undefined;
  readingOlder.value = false;
}
</script>

<template>
  <div class="flex min-w-0 flex-col gap-4">
    <WorkerOffNotice />
    <div class="flex flex-wrap items-center justify-between gap-3">
      <p class="text-sm text-muted-foreground">{{ runs.length }} runs loaded</p>
      <Button v-if="unavailable || stale" variant="outline" @click="session.retryRuns([...pipelineIds])">
        Retry activity
      </Button>
    </div>
    <p v-if="unavailable || stale" class="text-sm text-muted-foreground" role="status">
      Some activity could not be refreshed. Previously loaded runs remain visible.
    </p>
    <p v-if="loading && !runs.length" class="text-sm text-muted-foreground" role="status">Loading activity…</p>
    <FilterToggleGroup
      :model-value="filter"
      label="Filter runs"
      :items="filters"
      @update:model-value="filter = $event ?? 'all'"
    />
    <p
      v-if="!shown.length && !loading && !unavailable"
      class="rounded-2xl border border-dashed border-border p-4 text-sm text-muted-foreground"
    >
      {{ runs.length ? 'No run matches.' : 'No harvests yet. They appear here as soon as one is queued.' }}
    </p>
    <div v-if="shown.length" class="@container rounded-2xl border border-border bg-card">
      <table class="w-full text-sm @max-[46rem]:block @min-[46rem]:table-fixed" role="table" aria-label="Runs">
        <thead class="@max-[46rem]:sr-only" role="rowgroup">
          <tr class="border-b border-border text-left text-[13px] text-muted-foreground">
            <th class="w-[9rem] px-4 py-2.5 font-semibold">When</th>
            <th class="w-[24%] px-3 py-2.5 font-semibold">Section</th>
            <th class="w-[5.5rem] px-3 py-2.5 font-semibold">Run</th>
            <th class="w-[7rem] px-3 py-2.5 font-semibold">Result</th>
            <th class="px-3 py-2.5 pe-5 font-semibold">What it found</th>
          </tr>
        </thead>
        <tbody class="@max-[46rem]:block" role="rowgroup">
          <template v-for="{ run, problem, found } in rows" :key="run.id">
            <tr
              class="border-b border-border align-middle last:border-b-0 @min-[46rem]:h-12 @max-[46rem]:grid @max-[46rem]:grid-cols-[minmax(0,1fr)_auto] @max-[46rem]:items-center @max-[46rem]:gap-x-3 @max-[46rem]:gap-y-1 @max-[46rem]:p-3"
              role="row"
            >
              <td
                class="whitespace-nowrap @min-[46rem]:px-4 @max-[46rem]:text-xs @max-[46rem]:text-muted-foreground"
                role="cell"
              >
                <Tooltip :content="dateTimeOf(run.finishedAtUtc ?? run.queuedAtUtc)" :open-delay="200">
                  <ConsoleLink
                    :to="{ kind: 'source', id: props.source.sourceId, run: run.id }"
                    class="rounded-full font-medium text-primary underline-offset-2 hover:underline"
                    :class="touchLinkClass"
                    v-bind="{ 'aria-label': `Open ${runKindWords(run.kind)} run audit` }"
                  >
                    <HarvestPill tone="outline">
                      <time :datetime="run.finishedAtUtc ?? run.queuedAtUtc">
                        {{ ageOf(run.finishedAtUtc ?? run.queuedAtUtc, undefined, true) }}
                      </time>
                    </HarvestPill>
                  </ConsoleLink>
                </Tooltip>
              </td>
              <td class="min-w-0 truncate font-semibold @min-[46rem]:px-3 @max-[46rem]:order-3" role="cell">
                <Tooltip :content="session.sectionLabel(run.pipelineId)" :open-delay="200">
                  <ConsoleLink
                    :to="{ kind: 'pipeline', id: run.pipelineId }"
                    class="block truncate rounded hover:text-primary hover:underline"
                    :class="touchLineClass"
                  >
                    {{ session.sectionLabel(run.pipelineId) }}
                  </ConsoleLink>
                </Tooltip>
              </td>
              <td
                class="@min-[46rem]:px-3 @max-[46rem]:order-4 @max-[46rem]:text-end @max-[46rem]:text-xs @max-[46rem]:text-muted-foreground"
                role="cell"
              >
                {{ runKindWords(run.kind) }}
              </td>
              <td class="@min-[46rem]:px-3 @max-[46rem]:order-2 @max-[46rem]:justify-self-end" role="cell">
                <HarvestPill>{{ statusWords(run.status) }}</HarvestPill>
              </td>
              <td
                class="min-w-0 @min-[46rem]:px-3 @min-[46rem]:pe-5 @max-[46rem]:order-5 @max-[46rem]:col-span-full"
                role="cell"
              >
                <button
                  v-if="problem?.sentence"
                  type="button"
                  class="inline-flex max-w-full items-center gap-1.5 rounded py-1 text-start font-medium text-primary hover:underline"
                  :aria-expanded="expanded === run.id"
                  :aria-controls="`run-detail-${run.id}`"
                  @click="expanded = expanded === run.id ? undefined : run.id"
                >
                  <span class="truncate">{{ problem.label }}</span>
                  <span aria-hidden="true" :class="expanded === run.id ? 'rotate-90' : ''">›</span>
                </button>
                <Tooltip v-else :content="found" :open-delay="200">
                  <span
                    tabindex="0"
                    class="block truncate rounded focus-visible:outline-2 focus-visible:outline-ring"
                    :class="touchLineClass"
                  >
                    {{ problem?.label ?? found }}
                  </span>
                </Tooltip>
              </td>
            </tr>
            <tr
              v-if="problem?.sentence"
              v-show="expanded === run.id"
              class="border-b border-border bg-muted/40 last:border-b-0 @max-[46rem]:block"
              role="row"
            >
              <td :id="`run-detail-${run.id}`" colspan="5" class="px-4 py-3 @max-[46rem]:block" role="cell">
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
      </table>
    </div>
    <div v-if="session.client.value?.listOlderRuns && nextPages.length" class="flex flex-wrap items-center gap-3">
      <Button variant="outline" :is-disabled="readingOlder" @click="loadOlder">
        {{ readingOlder ? 'Loading older runs…' : olderUnavailable ? 'Retry older runs' : 'Load older runs' }}
      </Button>
      <p v-if="olderUnavailable" role="status" class="text-sm text-muted-foreground">
        Some older runs could not be loaded.
      </p>
    </div>
  </div>
</template>
