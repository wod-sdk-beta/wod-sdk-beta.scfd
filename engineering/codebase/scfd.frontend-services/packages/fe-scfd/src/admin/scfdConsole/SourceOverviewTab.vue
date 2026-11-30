<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue';
import { Icon, SeverityIconClasses, SeverityIcons } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { Heading } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import type { SourceOverviewModel, SourceSummaryModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import SourceActivityGrid from './SourceActivityGrid.vue';
import SourceCategoriesPanel from './SourceCategoriesPanel.vue';
import { useScfdConsole } from './ScfdConsole';
import { attentionGroups, type AttentionTab } from './SourceSummary';
import { AttentionTabWords, attentionAgeOf, dateTimeOf, OverviewWords, SeverityWords } from './SourceWords';

/**
 * A source's Overview answers "is this source healthy, and does it need me?". It opens with a row of two equal panels,
 * Attention then Categories, side by side once the tab is 54rem wide (the console's two-column width, as on Settings)
 * and stacked below that, Attention first. Attention lists only the problems that need action, each with the tab that
 * owns it: the source-wide ones first, then one group per section under its name, worst first; or one muted line when
 * nothing needs attention. Categories turns each section's collecting on or off (`SourceCategoriesPanel`). Activity, full
 * width below the row, draws the summary's days as a day grid; a day opens the Activity tab on it
 * (`SourceActivityGrid`). Each section's stages now and next live on the Pipelines tab. The summary is read only while
 * this tab is open, and again whenever a section's last run changes.
 */
defineOptions({ name: 'SourceOverviewTab' });
const props = defineProps<{ source: SourceOverviewModel }>();
const session = useScfdConsole();

const summary = shallowRef<SourceSummaryModel>();
const state = ref<'loading' | 'ready' | 'failed' | 'unavailable'>('loading');
const now = ref(new Date());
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
    void load();
  },
  { immediate: true },
);
// Until run events arrive over SignalR, a new or finished run reads the summary again: the source's last collection, or
// any section's last run of any kind. The section key is one string, since a new array on each overview poll would
// fire every time.
watch(
  [
    () => props.source.lastPostFollowUpCapture?.runId,
    () => props.source.lastPostFollowUpCapture?.status,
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

/** Pipelines opens on the section a problem belongs to. */
function focusSection(pipelineId?: string) {
  if (pipelineId) session.focusedPipelineId.value = pipelineId;
}
</script>

<template>
  <div class="@container/overview grid min-w-0 gap-5">
    <div class="grid min-w-0 gap-5 @min-[54rem]/overview:grid-cols-2" v-bind="{ 'data-overview-row': '' }">
      <section
        class="min-w-0 rounded-2xl border border-border bg-card"
        aria-label="Attention"
        v-bind="{ 'data-overview-panel': 'attention' }"
      >
        <h2 class="sr-only">Attention</h2>
        <div v-if="groups.length" class="divide-y divide-border">
          <div
            v-for="group in groups"
            :key="group.key"
            v-bind="{ 'data-attention-group': group.pipelineId ?? 'source' }"
          >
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
          {{ OverviewWords.NothingNeedsAttention }}
        </p>
      </section>
      <SourceCategoriesPanel :source="props.source" />
    </div>

    <SourceActivityGrid :source-id="props.source.sourceId" :summary="summary" :state="state" :now="now" />
  </div>
</template>
