<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue';
import { ChevronRight } from 'lucide-vue-next';
import { Icon, SeverityIconClasses, SeverityIcons } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { Heading } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import type { SourceOverviewModel, SourceSummaryModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import SourceActivityGrid from './SourceActivityGrid.vue';
import SourceStageCell from './SourceStageCell.vue';
import { useHarvestConsole } from './HarvestConsole';
import { WorkLabels } from './PipelineActivity';
import { isAutomaticSchedule } from './PipelineSchedule';
import {
  attentionGroups,
  onlyOnDemand,
  summarySectionRows,
  SummaryStageKinds,
  type AttentionTab,
} from './SourceSummary';
import {
  AttentionTabWords,
  attentionAgeOf,
  dateTimeOf,
  followerWords,
  moreSectionsWords,
  onDemandWords,
  OverviewWords,
  SeverityWords,
  webUrlOf,
} from './SourceWords';

/**
 * A source's Overview answers "is this source healthy, and does it need me?" in three panels. Attention lists only
 * the problems that need action, each with the tab that owns it: the source-wide ones first, then one group per
 * section under its name, worst first; or one muted line when nothing needs the operator. Pipelines
 * shows each section's Discover, Harvest and Process now and next: the last result, the cadence and the next run.
 * Activity draws the summary's days as a day grid; a day opens the Activity tab on it (`SourceActivityGrid`).
 * The summary is read only while this tab is open, and again whenever a section's last run changes.
 */
defineOptions({ name: 'SourceOverviewTab' });
const props = defineProps<{ source: SourceOverviewModel }>();
const session = useHarvestConsole();

const summary = shallowRef<SourceSummaryModel>();
const state = ref<'loading' | 'ready' | 'failed' | 'unavailable'>('loading');
const now = ref(new Date());
const expanded = ref(false);
let read: AbortController | null = null;
let clock: ReturnType<typeof setInterval> | undefined;

/** Reads the summary; a failed refresh keeps the last one on screen. */
async function load() {
  read?.abort();
  const client = session.client.value;
  if (!client?.getSourceSummary) {
    read = null;
    summary.value = undefined;
    state.value = 'unavailable';
    return;
  }
  const controller = new AbortController();
  read = controller;
  if (!summary.value) state.value = 'loading';
  const result = await client.getSourceSummary(props.source.sourceId, controller.signal);
  if (read !== controller || controller.signal.aborted) return;
  read = null;
  now.value = new Date();
  if (result.ok) {
    summary.value = result.value;
    state.value = 'ready';
  } else if (!summary.value) state.value = 'failed';
}

watch(
  [() => props.source.sourceId, () => session.client.value, () => session.containerId.value],
  () => {
    summary.value = undefined;
    expanded.value = false;
    void load();
  },
  { immediate: true },
);
// Until run events arrive over SignalR, a new or finished run reads the summary again: the source's last harvest, or
// any section's last run of any kind. The section key is one string, since a new array on each overview poll would
// fire every time.
watch(
  [
    () => props.source.lastHarvest?.runId,
    () => props.source.lastHarvest?.status,
    () =>
      props.source.sections
        .map((section) => `${section.lastRun?.runId ?? ''}:${section.lastRun?.status ?? ''}`)
        .join('|'),
  ],
  () => void load(),
);
onMounted(() => {
  clock = setInterval(() => (now.value = new Date()), 30_000);
});
onBeforeUnmount(() => {
  read?.abort();
  if (clock) clearInterval(clock);
});

const hasPipelinesTab = computed(
  () => props.source.family === 'instagram' || session.client.value?.pipelineStages !== undefined,
);
const hasSettingsTab = computed(
  () => session.canOperate.value && (session.canWrite('pipelines:manage') || session.canWrite('sources:manage')),
);
function tabShown(tab: AttentionTab) {
  return tab === 'pipelines' ? hasPipelinesTab.value : tab === 'settings' ? hasSettingsTab.value : true;
}

/** A section's name as the console names it, else the summary's. */
function labelOf(pipelineId: string) {
  const known = session.pipelineOf(pipelineId) || props.source.sections.some((row) => row.pipelineId === pipelineId);
  return known
    ? session.sectionLabel(pipelineId)
    : (summary.value?.sections.find((row) => row.pipelineId === pipelineId)?.name ?? session.sectionLabel(pipelineId));
}

const groups = computed(() =>
  attentionGroups(summary.value, { workerOff: session.localWorkerEnabled.value === false, sectionLabel: labelOf }),
);

const sections = computed(() => summary.value?.sections ?? []);
const ordered = computed(() => summarySectionRows(sections.value, now.value));
const shownSections = computed(() =>
  expanded.value ? [...ordered.value.shown, ...ordered.value.folded] : ordered.value.shown,
);
/** A section whose full harvest runs on its own schedule is not on demand, though none of its stages is scheduled. */
const capturesOnSchedule = computed(() =>
  sections.value.some((section) =>
    (session.pipelineOf(section.pipelineId)?.schedules ?? []).some(
      (schedule) => schedule.kind === 'capture' && isAutomaticSchedule(schedule),
    ),
  ),
);
const allOnDemand = computed(() => onlyOnDemand(sections.value) && !capturesOnSchedule.value);

/** Pipelines opens on the section a problem belongs to. */
function focusSection(pipelineId?: string) {
  if (pipelineId) session.focusedPipelineId.value = pipelineId;
}
</script>

<template>
  <div class="grid min-w-0 gap-5">
    <section
      class="min-w-0 rounded-2xl border border-border bg-card"
      aria-label="Attention"
      v-bind="{ 'data-overview-panel': 'attention' }"
    >
      <h2 class="sr-only">Attention</h2>
      <div v-if="groups.length" class="divide-y divide-border">
        <div v-for="group in groups" :key="group.key" v-bind="{ 'data-attention-group': group.pipelineId ?? 'source' }">
          <Heading
            v-if="group.label"
            :level="3"
            size="xs"
            weight="semibold"
            class="truncate px-4 pt-3 text-muted-foreground sm:px-6"
            v-bind="{ title: group.label, 'data-attention-heading': '' }"
          >
            {{ group.label }}
          </Heading>
          <ul class="divide-y divide-border" :aria-label="group.label ?? OverviewWords.WholeSource">
            <li
              v-for="row in group.rows"
              :key="row.key"
              class="flex items-start gap-3 px-4 py-3 text-sm sm:px-6"
              v-bind="{ 'data-attention': row.kind, 'data-severity': row.severity }"
            >
              <Icon
                :icon="SeverityIcons[row.severity]!"
                :size="16"
                class="mt-0.5 shrink-0"
                :class="SeverityIconClasses[row.severity]"
                :aria-label="SeverityWords[row.severity]"
              />
              <p class="min-w-0 flex-1 wrap-anywhere">{{ row.fact }}</p>
              <Tooltip v-if="attentionAgeOf(row.at, now)" :content="dateTimeOf(row.at)" :open-delay="200">
                <span class="shrink-0 text-xs leading-5 tabular-nums text-muted-foreground" v-bind="{ tabindex: 0 }">
                  {{ attentionAgeOf(row.at, now) }}
                </span>
              </Tooltip>
              <span v-if="tabShown(row.tab)" class="shrink-0" @click="focusSection(row.pipelineId)">
                <ConsoleLink
                  :to="{ kind: 'source', id: props.source.sourceId, tab: row.tab }"
                  class="relative inline-flex items-center gap-1 rounded font-medium text-primary underline-offset-4 hover:underline"
                  :class="CoarseHitArea.After"
                >
                  {{ AttentionTabWords[row.tab] }}
                  <PillIcon name="arrowRight" :size="12" />
                </ConsoleLink>
              </span>
            </li>
          </ul>
        </div>
      </div>
      <p v-if="state === 'loading'" class="px-4 py-3 text-sm text-muted-foreground sm:px-6" role="status">
        {{ OverviewWords.Checking }}
      </p>
      <div
        v-else-if="state === 'failed'"
        class="flex flex-wrap items-center gap-3 px-4 py-3 text-sm sm:px-6"
        role="status"
      >
        <p>{{ OverviewWords.SummaryFailed }}</p>
        <Button variant="outline" size="sm" @click="load">{{ OverviewWords.Retry }}</Button>
      </div>
      <p v-else-if="state === 'unavailable'" class="px-4 py-3 text-sm text-muted-foreground sm:px-6" role="status">
        {{ OverviewWords.SummaryUnavailable }}
      </p>
      <p
        v-else-if="!groups.length"
        class="px-4 py-3 text-sm text-muted-foreground sm:px-6"
        v-bind="{ 'data-attention-healthy': '' }"
      >
        {{ OverviewWords.NothingNeedsYou }}
      </p>
    </section>

    <section
      class="min-w-0 rounded-2xl border border-border bg-card"
      aria-label="Pipelines now and next"
      v-bind="{ 'data-overview-panel': 'pipelines' }"
    >
      <div class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 px-4 pt-5 pb-3 sm:px-6">
        <h2 class="text-lg font-semibold">
          <ConsoleLink
            v-if="hasPipelinesTab"
            :to="{ kind: 'source', id: props.source.sourceId, tab: 'pipelines' }"
            class="relative inline-flex items-center gap-1 rounded underline-offset-4 hover:text-primary hover:underline"
            :class="CoarseHitArea.After"
          >
            Pipelines
            <PillIcon name="arrowRight" :size="14" />
          </ConsoleLink>
          <template v-else>Pipelines</template>
        </h2>
        <p v-if="allOnDemand" class="text-sm text-muted-foreground" v-bind="{ 'data-on-demand': '' }">
          {{ onDemandWords(sections.length) }}
        </p>
      </div>
      <p v-if="!summary && state === 'loading'" class="px-4 pb-5 text-sm text-muted-foreground sm:px-6">
        {{ OverviewWords.LoadingSections }}
      </p>
      <p v-else-if="!summary" class="px-4 pb-5 text-sm text-muted-foreground sm:px-6">
        {{ OverviewWords.SectionsFailed }}
      </p>
      <p v-else-if="!sections.length" class="px-4 pb-5 text-sm text-muted-foreground sm:px-6">
        {{ OverviewWords.NoSections }}
      </p>
      <template v-else>
        <!-- Below `md` each section stacks as a card, one line per stage. `relative` anchors the head that turns sr-only
             there; unanchored, it sits against the page root and makes the whole document scroll. -->
        <table class="relative block w-full text-sm md:table md:table-fixed" role="table">
          <thead class="max-md:sr-only" role="rowgroup">
            <tr class="border-t border-border text-left text-xs text-muted-foreground" role="row">
              <th class="px-6 py-2.5 font-semibold md:w-[28%]" scope="col" role="columnheader">Section</th>
              <th
                v-for="kind in SummaryStageKinds"
                :key="kind"
                class="px-3 py-2.5 font-semibold last:pe-6"
                scope="col"
                role="columnheader"
              >
                {{ WorkLabels[kind] }}
              </th>
            </tr>
          </thead>
          <tbody class="block md:table-row-group" role="rowgroup">
            <tr
              v-for="section in shownSections"
              :key="section.pipelineId"
              class="block border-t border-border px-4 py-3 md:table-row md:h-14 md:p-0"
              role="row"
              v-bind="{ 'data-section': section.pipelineId }"
            >
              <th
                class="block pb-1 text-left font-semibold md:table-cell md:px-6 md:py-1.5 md:align-middle"
                scope="row"
                role="rowheader"
              >
                <a
                  v-if="webUrlOf(section.url)"
                  :href="webUrlOf(section.url)"
                  target="_blank"
                  rel="noopener noreferrer"
                  class="inline-flex max-w-full items-center gap-1 rounded hover:text-primary hover:underline"
                >
                  <span class="truncate">{{ labelOf(section.pipelineId) }}</span>
                  <PillIcon name="external" />
                </a>
                <span v-else class="block truncate">{{ labelOf(section.pipelineId) }}</span>
                <span
                  v-if="section.subscribers > 0"
                  class="block text-xs font-normal text-muted-foreground"
                  v-bind="{ 'data-followers': '' }"
                >
                  <ConsoleLink
                    v-if="session.canOperate.value"
                    :to="{ kind: 'subscribers', section: section.pipelineId }"
                    class="underline-offset-2 hover:text-primary hover:underline"
                  >
                    {{ followerWords(section.subscribers) }}
                  </ConsoleLink>
                  <template v-else>{{ followerWords(section.subscribers) }}</template>
                </span>
              </th>
              <td
                v-for="kind in SummaryStageKinds"
                :key="kind"
                class="flex min-w-0 items-center gap-2 md:table-cell md:px-3 md:py-1.5 md:align-middle md:last:pe-6"
                role="cell"
              >
                <span aria-hidden="true" class="w-16 shrink-0 text-xs text-muted-foreground md:hidden">
                  {{ WorkLabels[kind] }}
                </span>
                <SourceStageCell
                  :section="section"
                  :kind="kind"
                  :source-id="props.source.sourceId"
                  :now="now"
                  :linkable="hasPipelinesTab"
                />
              </td>
            </tr>
          </tbody>
        </table>
        <button
          v-if="ordered.folded.length"
          type="button"
          class="relative flex w-full items-center gap-2 rounded-b-2xl border-t border-border px-4 py-3 text-left text-sm font-semibold text-muted-foreground hover:text-foreground focus-visible:outline-2 focus-visible:outline-ring sm:px-6"
          :aria-expanded="expanded"
          v-bind="{ 'data-more-sections': '' }"
          @click="expanded = !expanded"
        >
          <ChevronRight :size="14" class="transition-transform" :class="expanded && 'rotate-90'" aria-hidden="true" />
          {{ expanded ? OverviewWords.ShowFewer : moreSectionsWords(ordered.folded.length) }}
        </button>
      </template>
    </section>

    <SourceActivityGrid :source-id="props.source.sourceId" :summary="summary" :state="state" :now="now" />
  </div>
</template>
