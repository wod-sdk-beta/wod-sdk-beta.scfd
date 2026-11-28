<script setup lang="ts">
import { computed } from 'vue';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';
import { HeatmapCalendarGrid, HeatmapCalendarGridFills } from '@wow-two-beta/fe/presentation/display';
import type { SourceSummaryModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import { useHarvestConsole } from './HarvestConsole';
import {
  activityCellsOf,
  activityTotalsWords,
  activityWindowOf,
  utcTodayOf,
  type ActivityDate,
} from './SourceActivityCells';
import { OverviewWords, utcDayOf } from './SourceWords';

/**
 * A source's runs and new posts per UTC day over the summary's 53 weeks, in the SDK's day grid: a red day with a cross
 * had a failed run, a green one ran cleanly, and the fill deepens with the day's new posts (`SourceActivityCells`).
 * Choosing a day opens the Activity tab on that day. The grid scrolls sideways inside the card on a narrow screen and
 * opens on the newest week; the key under it reads its fills from the grid's own table.
 */
defineOptions({ name: 'SourceActivityGrid' });
const props = defineProps<{
  sourceId: string;
  summary?: SourceSummaryModel;
  state: 'loading' | 'ready' | 'failed' | 'unavailable';
  now: Date;
}>();
const session = useHarvestConsole();

const today = computed(() => utcTodayOf(props.now));
const range = computed(() => activityWindowOf(today.value));
const cells = computed(() => activityCellsOf(props.summary?.days ?? [], range.value));
const totals = computed(() => activityTotalsWords(props.summary?.days ?? [], range.value));
/** Today's ring pulses while a stage of the source runs. */
const isLive = computed(
  () => props.summary?.sections.some((section) => section.stages.some((stage) => stage.activeRun)) ?? false,
);
const gridLabel = computed(
  () =>
    `Runs and new posts per day, ${utcDayOf(range.value.from.toString(), true)} to ${utcDayOf(range.value.to.toString(), true)}`,
);
/** The key's fill steps, faint to full. */
const steps = HeatmapCalendarGridFills.success.slice(1);
const failedFill = HeatmapCalendarGridFills.danger[2];

/** Opens the Activity tab on the chosen day. */
function open(date: ActivityDate | null) {
  if (date) session.navigation.value?.go({ kind: 'source', id: props.sourceId, tab: 'activity', day: date.toString() });
}
</script>

<template>
  <section
    class="min-w-0 rounded-2xl border border-border bg-card"
    aria-label="Activity per day"
    v-bind="{ 'data-overview-panel': 'activity' }"
  >
    <div class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 px-4 pt-5 pb-3 sm:px-6">
      <h2 class="text-lg font-semibold">
        <ConsoleLink
          :to="{ kind: 'source', id: props.sourceId, tab: 'activity' }"
          class="relative inline-flex items-center gap-1 rounded underline-offset-4 hover:text-primary hover:underline"
          :class="CoarseHitArea.After"
        >
          {{ OverviewWords.Activity }}
          <PillIcon name="arrowRight" :size="14" />
        </ConsoleLink>
      </h2>
      <p v-if="props.summary" class="text-sm text-muted-foreground" v-bind="{ 'data-activity-totals': '' }">
        {{ totals }}
      </p>
    </div>
    <p v-if="!props.summary && props.state === 'loading'" class="px-4 pb-5 text-sm text-muted-foreground sm:px-6">
      {{ OverviewWords.LoadingActivity }}
    </p>
    <p v-else-if="!props.summary" class="px-4 pb-5 text-sm text-muted-foreground sm:px-6">
      {{ OverviewWords.ActivityFailed }}
    </p>
    <div v-else class="flex min-w-0 flex-col gap-2 px-2.5 pb-4 sm:px-4.5">
      <HeatmapCalendarGrid
        :cells="cells"
        :from="range.from"
        :to="range.to"
        :today="today"
        :selected="null"
        :is-live="isLive"
        v-bind="{ 'aria-label': gridLabel }"
        @select="open"
      />
      <div
        class="flex flex-wrap items-center gap-x-4 gap-y-1 px-1.5 text-xs text-muted-foreground"
        v-bind="{ 'data-activity-key': '' }"
      >
        <span class="inline-flex items-center gap-1">
          {{ OverviewWords.FewerNewPosts }}
          <span
            v-for="fill in steps"
            :key="fill"
            aria-hidden="true"
            class="size-2.5 rounded-[2px]"
            :class="fill"
          ></span>
          {{ OverviewWords.MoreNewPosts }}
        </span>
        <span class="inline-flex items-center gap-1">
          <span aria-hidden="true" class="flex size-2.5 items-center justify-center rounded-[2px]" :class="failedFill">
            <svg viewBox="0 0 8 8" class="size-1.5 text-foreground/65 dark:text-destructive-foreground/90">
              <path d="M1.5 1.5l5 5M6.5 1.5l-5 5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
            </svg>
          </span>
          {{ OverviewWords.FailedRun }}
        </span>
      </div>
    </div>
  </section>
</template>
