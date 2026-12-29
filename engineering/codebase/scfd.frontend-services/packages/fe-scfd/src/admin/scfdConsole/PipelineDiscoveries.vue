<script setup lang="ts">
import { computed, onScopeDispose, ref, watch } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import {
  Card,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeaderCell,
  TableRow,
  InertPill,
  InertPillVariant,
} from '@wod-sdk-beta/fe/presentation/display';
import type { PipelineDiscoveryModel } from '../../contracts/PipelineStagesModel';

import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import { useTextFilterAddress } from '../../to-extract/router/hooks/UseFilterAddress';
import { wordsOfCode } from './CodeWords';
import { consoleTexts } from './ConsoleLanguage';
import { createLatestRead, createReadSlot, timed } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';

import ConsoleLink from './ConsoleLink.vue';
import { agoOf, clockOf, dateTimeOf } from './DateWords';
import { webUrlOf } from './WebAddresses';
import { useConsoleAddress } from './UseConsoleAddress';
import { useLanguageRead } from './UseLanguageRead';
import { type CursorPage, DiscoveryStatus } from '../../contracts';

import { CoarseHitArea, Padding, Radius, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { DiscoveryFilter } from './DiscoveryFilter';

import { PlaceKind } from './PlaceKind';

/** A section's previewed posts, newest found first, a page at a time: a table from `md` up, stacked cards below. */
defineOptions({ name: 'PipelineDiscoveries' });
const props = defineProps<{ contentSourceId: string; pipelineId: string }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().pipelines);
const words = computed(() => texts.value.discoveries);
const client = computed(() => session.client.value?.pipelineStages);
const filter = ref<DiscoveryFilter>(DiscoveryFilter.All);
useTextFilterAddress(
  { status: { state: filter, unset: DiscoveryFilter.All, choices: Object.values(DiscoveryFilter) } },
  useConsoleAddress(),
);
const NoRows: CursorPage<PipelineDiscoveryModel> = { data: [], next: '', hasMore: false };
const { data: page, state: readState, land, reset } = createReadSlot(NoRows);
const rows = computed(() => page.value.data);
const loading = computed(() => !!client.value && readState.value === ReadState.Loading);
/** The cursor of each page from the first to the one shown; the first page takes none. */
const cursors = ref<readonly (string | undefined)[]>([undefined]);
const limit = 50;
const states = computed(() => {
  const { all, choices } = words.value;
  return [
    { value: DiscoveryFilter.All, label: all },
    { value: DiscoveryFilter.Pending, label: choices.pending },
    { value: DiscoveryFilter.Captured, label: choices.captured },
    { value: DiscoveryFilter.Failed, label: choices.failed },
    { value: DiscoveryFilter.Gone, label: choices.gone },
  ];
});
/** Each state's pill tone. @internal */
const StateTones: Readonly<Record<DiscoveryStatus, InertPillVariant>> = {
  [DiscoveryStatus.Pending]: InertPillVariant.Info,
  [DiscoveryStatus.Captured]: InertPillVariant.Success,
  [DiscoveryStatus.Failed]: InertPillVariant.Danger,
  [DiscoveryStatus.Gone]: InertPillVariant.Neutral,
};

function restart() {
  if (cursors.value.length > 1) cursors.value = [undefined];
}
function showNext() {
  cursors.value = [...cursors.value, page.value.next];
}
function showPrevious() {
  cursors.value = cursors.value.slice(0, -1);
}

const read = createLatestRead(async (signal) => {
  const api = client.value;
  const status = filter.value === DiscoveryFilter.All ? undefined : filter.value;
  const cursor = cursors.value.at(-1);
  if (api) await land(signal, () => api.discoveries(props.pipelineId, cursor, limit, status, timed(signal)));
});
function load() {
  reset();
  return read.start();
}
watch([() => props.pipelineId, filter], restart);
watch([client, () => props.pipelineId, cursors, filter], load, { immediate: true });
useLanguageRead(read.start);
onScopeDispose(read.cancel);
</script>

<template>
  <section :aria-label="words.title" class="min-w-0">
    <Card :padding="Padding.Xl" :radius="Radius.Xxl" class="grid min-w-0 gap-3">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <h2 class="font-semibold">{{ words.title }}</h2>
        <div class="flex items-center gap-2 text-sm">
          <span>{{ words.status }}</span>
          <div class="w-32">
            <ChoicePicker v-model="filter" :choices="states" :label="words.status" />
          </div>
        </div>
      </div>
      <p v-if="!client" class="text-sm text-muted-foreground" role="alert">{{ words.notLoaded }}</p>
      <ReadFailure
        v-else-if="readState === ReadState.Unavailable"
        :what="texts.read.discoveries"
        :state="readState"
        :retry="load"
      />
      <p v-else-if="loading" class="text-sm text-muted-foreground" role="status">{{ words.loading }}</p>
      <p v-else-if="!rows.length" class="text-sm text-muted-foreground">{{ words.none }}</p>
      <Table v-else class="text-sm">
        <TableHead>
          <TableRow>
            <TableHeaderCell>{{ words.post }}</TableHeaderCell>
            <TableHeaderCell>{{ words.catalog }}</TableHeaderCell>
            <TableHeaderCell>{{ words.lastSeen }}</TableHeaderCell>
            <TableHeaderCell>{{ words.status }}</TableHeaderCell>
          </TableRow>
        </TableHead>
        <TableBody>
          <TableRow v-for="item in rows" :key="item.id" v-bind="{ 'data-discovery': item.id }">
            <TableCell class="md:max-w-72">
              <div class="min-w-0">
                <ConsoleLink
                  v-if="item.postId"
                  :to="{ kind: PlaceKind.Source, id: contentSourceId, post: item.postId }"
                  class="break-words text-primary hover:underline"
                  :class="['relative', CoarseHitArea.After]"
                >
                  {{ item.title || words.untitled }}
                </ConsoleLink>
                <a
                  v-else-if="webUrlOf(item.url)"
                  :href="webUrlOf(item.url)"
                  target="_blank"
                  rel="noopener noreferrer"
                  class="break-words text-primary hover:underline"
                  :class="['relative', CoarseHitArea.After]"
                >
                  {{ item.title || words.untitled }}
                </a>
                <span v-else class="break-words">{{ item.title || words.untitled }}</span>
                <p v-if="item.publishedAtUtc" class="mt-0.5 text-xs text-muted-foreground">
                  {{ words.published }}
                  <time :datetime="item.publishedAtUtc" v-bind="{ title: agoOf(item.publishedAtUtc) }">
                    {{ dateTimeOf(item.publishedAtUtc) }}
                  </time>
                </p>
              </div>
            </TableCell>
            <TableCell>
              <a
                v-if="webUrlOf(item.catalogUrl)"
                :href="webUrlOf(item.catalogUrl)"
                target="_blank"
                rel="noopener noreferrer"
                class="text-primary hover:underline"
                :class="['relative', CoarseHitArea.After]"
              >
                {{ words.page }}
              </a>
              <span v-else class="text-muted-foreground">{{ words.page }}</span>
            </TableCell>
            <TableCell class="md:whitespace-nowrap">
              <time :datetime="item.lastSeenAtUtc" v-bind="{ title: agoOf(item.lastSeenAtUtc) }">
                {{ dateTimeOf(item.lastSeenAtUtc) }}
              </time>
            </TableCell>
            <TableCell>
              <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
                <InertPill :variant="StateTones[item.status]" v-bind="{ 'data-discovery-state': item.status }">
                  {{ wordsOfCode(words.pills, item.status) }}
                </InertPill>
                <span v-if="item.status === DiscoveryStatus.Pending" class="text-xs text-muted-foreground">
                  {{ words.nextCapture(clockOf(item.nextDetailAtUtc)) }}
                </span>
              </div>
            </TableCell>
          </TableRow>
        </TableBody>
      </Table>
      <div v-if="cursors.length > 1 || page.hasMore" class="flex gap-2">
        <Button
          :size="Size.Sm"
          :variant="ButtonVariant.Outline"
          :is-disabled="cursors.length === 1 || loading"
          @click="showPrevious"
        >
          {{ words.previous }}
        </Button>
        <Button
          :size="Size.Sm"
          :variant="ButtonVariant.Outline"
          :is-disabled="!page.hasMore || loading"
          @click="showNext"
        >
          {{ words.next }}
        </Button>
      </div>
    </Card>
  </section>
</template>
