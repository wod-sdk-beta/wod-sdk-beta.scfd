<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue';
import { Icon, SeverityIconClasses, SeverityIcons } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea, Padding, Size } from '@wow-two-beta/fe/foundation/styles';
import { Button, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import { Card, Heading, HeadingSize } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { type PostSourceOverviewModel, type PostSourceSummaryModel, PostSourceFamily } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import PostSourceActivityGrid from './PostSourceActivityGrid.vue';
import SourceCategoriesPanel from './SourceCategoriesPanel.vue';
import { useScfdConsole } from './ScfdConsole';
import { attentionGroups, type AttentionTab } from './PostSourceSummary';
import { AttentionTabWords, attentionAgeOf, dateTimeOf, OverviewWords, SeverityWords } from './PostSourceWords';
import { ReadState } from './ReadState';
import { PostSourceTab } from './PostSourceTab';
import { Glyph } from './PostGlyphs';
import { PlaceKind } from './PlaceKind';
import { ActivityState } from './ActivityState';

/**
 * A source's Overview answers "is this source healthy, and does it need me?". Once the tab is 64rem wide it is a main
 * column beside a 22rem side column, as on the post page: Categories then Activity in the main column, Attention in the
 * side column. Narrower, one column, Attention first. Attention lists only the problems that need action, each with the
 * tab that owns it: the source-wide ones first, then one group per section under its name, worst first; or one muted
 * line when nothing needs attention. Categories turns each section's collecting on or off (`SourceCategoriesPanel`).
 * Activity draws the summary's days as a day grid; a day opens the Runs tab on it (`PostSourceActivityGrid`), and its Retry
 * reads the summary again. Each section's stages now and next live on the Pipelines tab. The summary is read only while
 * this tab is open, and again whenever a section's last run changes.
 */
defineOptions({ name: 'PostSourceOverviewTab' });
const props = defineProps<{ source: PostSourceOverviewModel }>();
const session = useScfdConsole();

const summary = shallowRef<PostSourceSummaryModel>();
const state = ref<ActivityState>(ActivityState.Loading);
const now = ref(new Date());
let read: AbortController | null = null;
let clock: ReturnType<typeof setInterval> | undefined;

/** Reads the summary; a failed refresh keeps the last one on screen. */
async function load() {
  read?.abort();
  const client = session.client.value;
  if (!client?.getPostSourceSummary) {
    read = null;
    summary.value = undefined;
    state.value = ActivityState.Unavailable;
    return;
  }
  const controller = new AbortController();
  read = controller;
  if (!summary.value) state.value = ActivityState.Loading;
  const result = await client.getPostSourceSummary(props.source.postSourceId, controller.signal);
  if (read !== controller || controller.signal.aborted) return;
  read = null;
  now.value = new Date();
  if (result.ok) {
    summary.value = result.value;
    state.value = ActivityState.Ready;
  } else if (!summary.value) state.value = ActivityState.Failed;
}

watch(
  [() => props.source.postSourceId, () => session.client.value],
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
  () => props.source.family === PostSourceFamily.Instagram || session.client.value?.pipelineStages !== undefined,
);
const hasSettingsTab = computed(
  () => session.canOperate.value && (session.can('pipelines:manage') || session.can('sources:manage')),
);
function tabShown(tab: AttentionTab) {
  return tab === PostSourceTab.Pipelines
    ? hasPipelinesTab.value
    : tab === PostSourceTab.Settings
      ? hasSettingsTab.value
      : true;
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

/** Pipelines opens on the section a problem belongs to; the row's link calls it as it is followed. */
function focusSection(pipelineId?: string) {
  if (pipelineId) session.focusedPipelineId.value = pipelineId;
}
</script>

<template>
  <div class="@container/overview min-w-0">
    <!--
      Wide: the main column (Categories, then Activity) beside a 22rem side column holding Attention. Narrow: one
      column, Attention first.
    -->
    <div
      class="grid min-w-0 items-start gap-3 sm:gap-6 xl:gap-8 @5xl/overview:grid-cols-[minmax(0,1fr)_22rem]"
      v-bind="{ 'data-overview-row': '' }"
    >
      <aside
        class="min-w-0 @5xl/overview:col-start-2 @5xl/overview:row-start-1"
        aria-label="Attention"
        v-bind="{ 'data-overview-panel': 'attention' }"
      >
        <Card :padding="Padding.Xl" class="min-w-0">
          <h2 class="text-lg font-semibold">Attention</h2>
          <!-- The last row's bottom padding gives way to the card's own. -->
          <div v-if="groups.length" class="mt-1 -mb-3 divide-y divide-border">
            <div
              v-for="group in groups"
              :key="group.key"
              v-bind="{ 'data-attention-group': group.pipelineId ?? 'source' }"
            >
              <Heading
                v-if="group.label"
                :level="3"
                :size="HeadingSize.Xs"
                weight="semibold"
                class="truncate pt-3 text-muted-foreground"
                v-bind="{ title: group.label, 'data-attention-heading': '' }"
              >
                {{ group.label }}
              </Heading>
              <ul class="divide-y divide-border" :aria-label="group.label ?? OverviewWords.WholePostSource">
                <li
                  v-for="row in group.rows"
                  :key="row.key"
                  class="flex items-start gap-3 py-3 text-sm"
                  v-bind="{ 'data-attention': row.kind, 'data-severity': row.severity }"
                >
                  <Icon
                    :icon="SeverityIcons[row.severity]!"
                    :size="16"
                    class="mt-0.5 shrink-0"
                    :class="SeverityIconClasses[row.severity]"
                    :aria-label="SeverityWords[row.severity]"
                  />
                  <div class="min-w-0 flex-1">
                    <p class="wrap-anywhere">{{ row.fact }}</p>
                    <div
                      v-if="attentionAgeOf(row.at, now) || tabShown(row.tab)"
                      class="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1"
                    >
                      <Tooltip v-if="attentionAgeOf(row.at, now)" :content="dateTimeOf(row.at)" :open-delay="200">
                        <span class="text-xs leading-5 tabular-nums text-muted-foreground" v-bind="{ tabindex: 0 }">
                          {{ attentionAgeOf(row.at, now) }}
                        </span>
                      </Tooltip>
                      <ConsoleLink
                        v-if="tabShown(row.tab)"
                        :to="{ kind: PlaceKind.Source, id: props.source.postSourceId, tab: row.tab }"
                        class="relative inline-flex items-center gap-1 rounded font-medium text-primary underline-offset-4 hover:underline"
                        :class="CoarseHitArea.After"
                        @click="focusSection(row.pipelineId)"
                      >
                        {{ AttentionTabWords[row.tab] }}
                        <PillIcon :name="Glyph.ArrowRight" :size="12" />
                      </ConsoleLink>
                    </div>
                  </div>
                </li>
              </ul>
            </div>
          </div>
          <p v-if="state === ReadState.Loading" class="mt-3 text-sm text-muted-foreground" role="status">
            {{ OverviewWords.Checking }}
          </p>
          <div
            v-else-if="state === ActivityState.Failed"
            class="mt-3 flex flex-wrap items-center gap-3 text-sm"
            role="status"
          >
            <p>{{ OverviewWords.SummaryFailed }}</p>
            <Button :variant="ButtonVariant.Outline" :size="Size.Sm" @click="load">{{ OverviewWords.Retry }}</Button>
          </div>
          <p v-else-if="state === ReadState.Unavailable" class="mt-3 text-sm text-muted-foreground" role="status">
            {{ OverviewWords.SummaryUnavailable }}
          </p>
          <p
            v-else-if="!groups.length"
            class="mt-3 text-sm text-muted-foreground"
            v-bind="{ 'data-attention-healthy': '' }"
          >
            {{ OverviewWords.NothingNeedsAttention }}
          </p>
        </Card>
      </aside>
      <div
        class="grid min-w-0 gap-3 sm:gap-6 xl:gap-8 @5xl/overview:col-start-1 @5xl/overview:row-start-1"
        v-bind="{ 'data-overview-main': '' }"
      >
        <SourceCategoriesPanel :source="props.source" />
        <PostSourceActivityGrid
          :post-source-id="props.source.postSourceId"
          :summary="summary"
          :state="state"
          :now="now"
          @retry="load"
        />
      </div>
    </div>
  </div>
</template>
