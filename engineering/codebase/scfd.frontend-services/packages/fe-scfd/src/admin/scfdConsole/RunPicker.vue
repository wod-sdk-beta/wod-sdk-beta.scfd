<script setup lang="ts">
import { computed } from 'vue';
import { CoarseHitArea, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { InertPill } from '@wod-sdk-beta/fe/presentation/display';
import {
  SelectPicker,
  SelectPickerContent,
  SelectPickerItem,
  SelectPickerTrigger,
  SelectPickerValue,
} from '@wod-sdk-beta/fe/presentation/forms';
import type { RunModel } from '../../contracts/EngineModels';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { dateTimeOf } from './DateWords';
import { RunTones, runCounts } from './PipelineActivity';
import { statusWords } from './RunWords';

/** Chooses the run a stage's canvas shows: the latest one, followed live, or an earlier one. */
defineOptions({ name: 'RunPicker' });

const props = defineProps<{
  /** The stage's known runs, newest first. */
  runs: readonly RunModel[];
  /** The earlier run on screen; none while the latest is followed. */
  opened?: RunModel | undefined;
  /** The control's accessible name. */
  label: string;
  /** Whether it stands in a line of small text, drawn as that text. */
  isInline?: boolean;
}>();
const emit = defineEmits<{ open: [id?: string] }>();
defineSlots<{
  /** What the closed control shows in place of the choice. */
  default?(): unknown;
}>();

/** The choice that follows the latest run. @internal */
const Latest = '';

/** An opened run may be older than the loaded ones, and is still a choice. */
const choices = computed(() => {
  const { opened, runs } = props;
  return opened && !runs.some((run) => run.id === opened.id) ? [...runs, opened] : runs;
});

function describe(run: RunModel) {
  return {
    at: dateTimeOf(run.startedAtUtc ?? run.queuedAtUtc),
    status: statusWords(run.status),
    counts: runCounts(run),
  };
}

function pick(id: string | null) {
  if (id !== null && id !== (props.opened?.id ?? Latest)) emit('open', id || undefined);
}
</script>

<template>
  <SelectPicker :model-value="opened?.id ?? Latest" @update:model-value="pick">
    <SelectPickerTrigger
      :is-full-width="!isInline"
      :size="isInline ? Size.Xs : Size.Md"
      class="min-w-0"
      :class="
        isInline && [
          'relative gap-1 border-border bg-card font-normal text-muted-foreground shadow-none tabular-nums hover:bg-muted hover:text-foreground pointer-coarse:text-xs',
          CoarseHitArea.After,
        ]
      "
      v-bind="{ 'aria-label': label, 'data-run-picker': '' }"
    >
      <SelectPickerValue v-if="!$slots.default" />
      <slot></slot>
    </SelectPickerTrigger>
    <SelectPickerContent
      :has-trigger-width="false"
      class="max-w-[calc(100dvw-2rem)] [&_[role=option]]:shrink-0 [@media(max-height:499px)]:[&_[role=listbox]]:max-h-40"
    >
      <SelectPickerItem :item-key="Latest" :label="PipelinesTexts.canvasRuns.followLatest" />
      <SelectPickerItem
        v-for="{ run, words } in choices.map((row) => ({ run: row, words: describe(row) }))"
        :key="run.id"
        :item-key="run.id"
        :label="`${words.at} · ${words.status}`"
        :text="[words.at, words.status, words.counts].join(' ')"
      >
        <span class="grid min-w-0 gap-0.5" v-bind="{ 'data-run-choice': run.id }">
          <span class="flex items-center gap-2 tabular-nums">
            {{ words.at }}
            <InertPill :variant="RunTones[run.status]">{{ words.status }}</InertPill>
          </span>
          <span class="truncate text-xs text-muted-foreground">{{ words.counts }}</span>
        </span>
      </SelectPickerItem>
    </SelectPickerContent>
  </SelectPicker>
</template>
