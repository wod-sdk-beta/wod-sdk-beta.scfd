<script setup lang="ts">
import { computed, ref, useId } from 'vue';
import { Button, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import { Card } from '@wow-two-beta/fe/presentation/display';
import type { PostSourceOverviewModel } from '../../contracts';
import ToggleTileGrid from './ToggleTileGrid.vue';
import { useScfdConsole } from './ScfdConsole';
import { postSourcePauseReason } from './PostSourcePresentation';
import { CategoryWords } from './PostSourceWords';
import { isSectionOn, usePostSourceSectionRows } from './UsePostSourceSectionRows';
import { Padding, Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * A source's categories on its Overview: every section its reader lists, and any section a pipeline collects outside
 * that list, as one tile each, a selected tile meaning the category is collected. A tap applies at once through the
 * session, as the Settings switch does; turning a category off only stops its capture, so its pipeline and settings
 * stay. The tile shows the state it asked for while its call is on its way and falls back to the saved state when the
 * call fails, which the session reports where the console shows every failed action. The tiles take no taps without
 * the right to manage sections, while any change is pending, or while the source cannot be read; one this server's
 * reader cannot start takes none either. A category its stages collect is on while its pipeline runs, and a tap pauses
 * or resumes that pipeline, its stages kept.
 */
defineOptions({ name: 'SourceCategoriesPanel' });
const props = defineProps<{ source: PostSourceOverviewModel }>();
const session = useScfdConsole();
const headingId = useId();
const { rows, toggle } = usePostSourceSectionRows(() => props.source.postSourceId);

const canManage = computed(() => session.canOperate.value && session.can('pipelines:manage'));
const canCapture = computed(() => session.canCapture(props.source.postSourceId));
const pauseReason = computed(() =>
  postSourcePauseReason(props.source.postSourceStatus ?? session.postSourceOf(props.source.postSourceId)?.status),
);
const metadata = computed(() => session.capabilities.value[props.source.postSourceId]);
const capabilityError = computed(() => session.capabilityErrors.value[props.source.postSourceId]);
const isDisabled = computed(() => !canManage.value || session.pending.value || !!pauseReason.value);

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
        <ToggleTileGrid
          v-if="options.length"
          :options="options"
          :model-value="selected"
          :pending-values="pendingValues"
          :is-disabled="isDisabled"
          v-bind="{ 'aria-labelledby': headingId }"
          @toggle="(value: string, on: boolean) => void change(value, on)"
        />
        <div
          v-else-if="capabilityError"
          class="flex flex-wrap items-center gap-3 text-sm"
          role="status"
          v-bind="{ 'data-categories-failed': '' }"
        >
          <p>{{ CategoryWords.Failed }}</p>
          <Button
            :variant="ButtonVariant.Outline"
            :size="Size.Sm"
            @click="session.retryCapabilities(props.source.postSourceId)"
          >
            {{ CategoryWords.Retry }}
          </Button>
        </div>
        <p v-else class="text-sm text-muted-foreground" role="status">
          {{ metadata ? CategoryWords.None : CategoryWords.Reading }}
        </p>
        <p v-if="options.length && pauseReason" class="mt-3 text-xs text-muted-foreground">{{ pauseReason }}</p>
      </div>
    </Card>
  </section>
</template>
