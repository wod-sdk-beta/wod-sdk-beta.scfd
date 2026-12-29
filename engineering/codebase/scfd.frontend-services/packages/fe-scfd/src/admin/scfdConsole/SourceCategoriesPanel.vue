<script setup lang="ts">
import { computed, ref, useId } from 'vue';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { type ContentSourceOverviewModel, ScfdScopeConstants } from '../../contracts';
import ToggleTileGrid from './ToggleTileGrid.vue';
import { useScfdConsole } from './ScfdConsole';
import { consoleTexts } from './ConsoleLanguage';
import { contentSourcePauseReason, contentSourceUnavailableReason } from './ContentSourcePresentation';
import { CategoryWords } from './OverviewWords';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { useContentSourceCapabilities } from './UseContentSourceCapabilities';
import { isSectionOn, useContentSourceSectionRows } from './UseContentSourceSectionRows';
import { Padding } from '@wod-sdk-beta/fe/foundation/styles';

/** A source's categories on its Overview: one tile per section, a selected tile meaning it is collected. */
defineOptions({ name: 'SourceCategoriesPanel' });
const props = defineProps<{ source: ContentSourceOverviewModel }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().processing.read);
const headingId = useId();
const { rows, toggle } = useContentSourceSectionRows(() => props.source.contentSourceId);

const canManage = computed(() => session.canOperate.value && session.can(ScfdScopeConstants.pipelinesManage));
const canCapture = computed(() => session.canCapture(props.source.contentSourceId));
const pauseReason = computed(() => contentSourcePauseReason(props.source.contentSourceStatus));
const {
  capabilities,
  error: capabilityError,
  retry: retryCapabilities,
} = useContentSourceCapabilities(() => props.source.contentSourceId);
/** A tile reads as collected from its pipeline, so without the pipelines no tile can be shown or switched. */
const { pipelineState } = session;
const isDisabled = computed(() => !canManage.value || session.pending.value || !!pauseReason.value);
/** Stands in for the empty state: an unavailable source's reader lists nothing on this host. */
const unavailableReason = computed(() => contentSourceUnavailableReason(props.source));

/** The state each tile asked for, kept only while its call is on its way. */
const asked = ref<Readonly<Record<string, boolean>>>({});
const options = computed(() =>
  rows.value.map((row) => ({
    value: row.key,
    label: row.label,
    isDisabled: !row.pipeline && !canCapture.value,
  })),
);
const selected = computed(() =>
  rows.value.filter((row) => asked.value[row.key] ?? isSectionOn(row)).map((row) => row.key),
);
const pendingValues = computed(() => Object.keys(asked.value));

async function change(value: string, on: boolean) {
  const row = rows.value.find((item) => item.key === value);
  if (!row || isDisabled.value || value in asked.value) return;
  asked.value = { ...asked.value, [value]: on };
  try {
    await toggle(row, on);
  } finally {
    asked.value = Object.fromEntries(Object.entries(asked.value).filter(([key]) => key !== value));
  }
}
</script>

<template>
  <section class="min-w-0" :aria-labelledby="headingId" v-bind="{ 'data-overview-panel': 'categories' }">
    <Card :padding="Padding.Xl" class="min-w-0">
      <h2 :id="headingId" class="text-lg font-semibold">{{ CategoryWords.Heading }}</h2>
      <div class="mt-3">
        <p v-if="pipelineState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
          {{ CategoryWords.Reading }}
        </p>
        <ReadFailure
          v-else-if="!isReadKnown(pipelineState)"
          :what="texts.categories"
          :state="pipelineState"
          :retry="session.refresh"
        />
        <ToggleTileGrid
          v-else-if="options.length"
          :options="options"
          :model-value="selected"
          :pending-values="pendingValues"
          :is-disabled="isDisabled"
          v-bind="{ 'aria-labelledby': headingId }"
          @toggle="(value: string, on: boolean) => void change(value, on)"
        />
        <ReadFailure
          v-else-if="capabilityError"
          :what="texts.sourceCategories"
          :state="ReadState.Unavailable"
          :retry="retryCapabilities"
          v-bind="{ 'data-categories-failed': '' }"
        />
        <p v-else class="text-sm text-muted-foreground" role="status">
          {{ unavailableReason || (capabilities ? CategoryWords.None : CategoryWords.Reading) }}
        </p>
        <p v-if="options.length && pauseReason" class="mt-3 text-xs text-muted-foreground">{{ pauseReason }}</p>
      </div>
    </Card>
  </section>
</template>
