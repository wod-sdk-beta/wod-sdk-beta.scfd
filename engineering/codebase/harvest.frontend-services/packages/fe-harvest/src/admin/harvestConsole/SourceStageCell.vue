<script setup lang="ts">
import { computed } from 'vue';
import { Repeat } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import type { SourceSummarySectionModel } from '../../contracts';
import type { PipelineStageKind } from '../../contracts/PipelineStagesModel';
import ConsoleLink from './ConsoleLink.vue';
import HarvestPill from './HarvestPill.vue';
import { useHarvestConsole, type ConsolePlace } from './HarvestConsole';
import { stageCellOf } from './SourceSummary';
import { OverviewWords, tipText, TipLineClass, type StageNextWords } from './SourceWords';

/**
 * One stage of a section on the Overview: its active or last run as a status pill with a compact age, then its cadence
 * and next run. The stacked tooltip gives the stage, the full date and the outcome; the cell opens Pipelines on the
 * section. From `md` up the two parts stack in a table cell; below it they share one 32px line, which grows to 44px
 * under a coarse pointer so a finger's hit area (`CoarseHitArea`) never reaches the next stage's line.
 */
defineOptions({ name: 'SourceStageCell' });
const props = defineProps<{
  section: SourceSummarySectionModel;
  kind: PipelineStageKind;
  sourceId: string;
  now: Date;
  /** Whether the source has a Pipelines tab to open. */
  linkable: boolean;
}>();
const session = useHarvestConsole();
const cell = computed(() =>
  stageCellOf(props.section, props.kind, props.now, props.linkable ? OverviewWords.OpenInPipelines : undefined),
);
const pipelines = computed<ConsolePlace>(() => ({ kind: 'source', id: props.sourceId, tab: 'pipelines' }));
const NextToneClass: Record<StageNextWords['tone'], string> = {
  default: 'text-foreground',
  muted: 'text-muted-foreground',
  warning: 'font-semibold text-warning',
};

/** Pipelines opens on this section. */
function focusSection() {
  session.focusedPipelineId.value = props.section.pipelineId;
}
</script>

<template>
  <Tooltip :content="tipText(cell.tip)" :open-delay="200">
    <template #content>
      <span v-for="(line, index) in cell.tip" :key="index" class="block" :class="line.tone && TipLineClass[line.tone]">
        {{ line.text }}
      </span>
    </template>
    <component
      :is="props.linkable ? ConsoleLink : 'span'"
      class="relative flex w-full min-w-0 items-center gap-x-2 rounded-md focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring max-md:h-8 max-md:pointer-coarse:h-11 md:flex-col md:items-start md:gap-y-0.5"
      :class="CoarseHitArea.After"
      v-bind="
        props.linkable
          ? { to: pipelines, 'data-stage-cell': props.kind }
          : { tabindex: 0, 'data-stage-cell': props.kind }
      "
      @click="focusSection"
    >
      <span class="flex shrink-0 items-center gap-1.5">
        <HarvestPill v-if="cell.result" :tone="cell.result.tone" class="capitalize">
          {{ cell.result.status }}
        </HarvestPill>
        <HarvestPill v-else-if="cell.stage" tone="dashed">{{ OverviewWords.NotRunYet }}</HarvestPill>
        <span v-else class="text-muted-foreground">—</span>
        <span v-if="cell.result" class="text-xs tabular-nums text-muted-foreground">{{ cell.result.age }}</span>
      </span>
      <span v-if="cell.next" class="flex min-w-0 items-center gap-1 text-xs">
        <template v-if="cell.cadence">
          <Icon :icon="Repeat" :size="12" class="shrink-0 text-muted-foreground" aria-label="every" />
          <span class="shrink-0 tabular-nums text-muted-foreground">{{ cell.cadence }}</span>
          <span class="text-muted-foreground" aria-hidden="true">·</span>
        </template>
        <span class="truncate tabular-nums" :class="NextToneClass[cell.next.tone]" v-bind="{ 'data-stage-next': '' }">
          {{ cell.next.text }}
        </span>
      </span>
    </component>
  </Tooltip>
</template>
