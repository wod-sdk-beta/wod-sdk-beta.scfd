<script setup lang="ts">
import { computed } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card, HeatmapCalendarGridFills } from '@wod-sdk-beta/fe/presentation/display';
import type { ContentSourceSummaryModel } from '../../contracts';
import { CalendarHeatmap } from '../../to-extract/presentation/display/calendarHeatmap';
import { useScfdConsole } from './ScfdConsole';
import {
  activityCellsOf,
  activityDateOf,
  activityTotalsWords,
  activityWindowOf,
  utcTodayOf,
  type ActivityDate,
} from './ContentSourceActivityCells';
import { OverviewWords } from './OverviewWords';
import { utcDayOf } from './DateWords';
import { Padding, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { ContentSourceTab } from './ContentSourceTab';
import { ActivityFigureKey } from './ActivityFigureKey';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { consoleTexts } from './ConsoleLanguage';

/** A source's runs and new posts per UTC day from its first activity, in the day grid (`CalendarHeatmap`). */
defineOptions({ name: 'ContentSourceActivityGrid' });
const props = defineProps<{
  contentSourceId: string;
  summary?: ContentSourceSummaryModel;
  /** How far the summary's read has got; `missing` on a server that reports none. */
  state: ReadState;
  now: Date;
  /** Reads the summary again after a failed read. */
  retry: () => unknown;
}>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().posts.activity);

/** Today as text, which stays equal as `now` moves on, so the grid is drawn again only for a new day. */
const todayText = computed(() => utcTodayOf(props.now).toString());
const today = computed(() => activityDateOf(todayText.value)!);
const range = computed(() => activityWindowOf(today.value, props.summary?.days ?? []));
const cells = computed(() => activityCellsOf(props.summary?.days ?? [], range.value));
const totals = computed(() => activityTotalsWords(props.summary?.days ?? [], range.value));
/** Today's ring pulses while a stage of the source runs. */
const isLive = computed(
  () => props.summary?.sections.some((section) => section.stages.some((stage) => stage.activeRun)) ?? false,
);
const gridLabel = computed(() =>
  texts.value.grid(utcDayOf(range.value.from.toString(), true), utcDayOf(range.value.to.toString(), true)),
);
/** The key's fill steps, faint to full. */
const steps = HeatmapCalendarGridFills.success.slice(1);
const failedFill = HeatmapCalendarGridFills.danger[2];

/** Opens the Runs tab on the chosen day. */
function open(date: ActivityDate | null) {
  if (date)
    session.navigation.value?.go({
      kind: PlaceKind.Source,
      id: props.contentSourceId,
      tab: ContentSourceTab.Runs,
      day: date.toString(),
    });
}
</script>

<template>
  <section class="min-w-0" :aria-label="texts.title" v-bind="{ 'data-overview-panel': 'activity' }">
    <Card :padding="Padding.Xl" class="flex min-w-0 flex-col gap-3">
      <div class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
        <h2 class="text-lg font-semibold">{{ OverviewWords.Activity }}</h2>
        <p v-if="props.summary" class="text-sm text-muted-foreground" v-bind="{ 'data-activity-totals': '' }">
          {{ totals }}
        </p>
      </div>
      <!-- The grid draws its own 6px inset; the negative margin lines its first week up with the heading. -->
      <div v-if="props.summary" class="-mx-1.5 flex min-w-0 flex-col gap-2">
        <CalendarHeatmap
          :cells="cells"
          :from="range.from"
          :to="range.to"
          :today="today"
          :selected="null"
          :is-live="isLive"
          v-bind="{ 'aria-label': gridLabel }"
          @select="open"
        >
          <template #tooltip="{ day, cell, isTouch }">
            <div class="flex flex-col gap-1.5" v-bind="{ 'data-activity-card': day.toString() }">
              <p class="text-sm font-semibold">{{ cell?.heading ?? utcDayOf(day.toString()) }}</p>
              <ul v-if="cell?.figures.length" class="grid grid-cols-[auto_1fr] gap-x-1.5 gap-y-0.5">
                <li
                  v-for="figure in cell.figures"
                  :key="figure.key"
                  class="col-span-2 grid grid-cols-subgrid"
                  :class="figure.key === ActivityFigureKey.Failed && 'text-destructive'"
                  v-bind="{ 'data-activity-figure': figure.key }"
                >
                  <!-- The space keeps the line's text; a grid draws no item for white space alone. -->
                  <span class="text-end font-medium tabular-nums">{{ figure.count }}</span>
                  {{ ' ' }}
                  <span>{{ figure.word }}</span>
                </li>
              </ul>
              <Button
                v-if="isTouch"
                :size="Size.Sm"
                :variant="ButtonVariant.Outline"
                is-full-width
                class="mt-1"
                @click="open(day)"
              >
                {{ texts.open }}
              </Button>
            </div>
          </template>
        </CalendarHeatmap>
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
            <span
              aria-hidden="true"
              class="flex size-2.5 items-center justify-center rounded-[2px]"
              :class="failedFill"
            >
              <svg viewBox="0 0 8 8" class="size-1.5 text-foreground/65 dark:text-destructive-foreground/90">
                <path d="M1.5 1.5l5 5M6.5 1.5l-5 5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
              </svg>
            </span>
            {{ OverviewWords.FailedRun }}
          </span>
        </div>
      </div>
      <p v-else-if="props.state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
        {{ OverviewWords.LoadingActivity }}
      </p>
      <ReadFailure
        :what="texts.read"
        :state="props.state"
        :retry="props.retry"
        v-bind="{ 'data-activity-failed': '' }"
      />
    </Card>
  </section>
</template>
