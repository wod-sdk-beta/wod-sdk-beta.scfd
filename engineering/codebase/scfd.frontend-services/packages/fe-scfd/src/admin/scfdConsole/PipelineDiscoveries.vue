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
import { createLatestRead, createReadSlot, timed } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';

import ConsoleLink from './ConsoleLink.vue';
import { agoOf, clockOf, dateTimeOf } from './DateWords';
import { webUrlOf } from './WebAddresses';
import { type CursorPage, DiscoveryStatus } from '../../contracts';

import { Padding, Radius, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { DiscoveryFilter } from './DiscoveryFilter';

import { PlaceKind } from './PlaceKind';

/** A section's previewed posts, newest found first, a page at a time: a table from `md` up, stacked cards below. */
defineOptions({ name: 'PipelineDiscoveries' });
const props = defineProps<{ contentSourceId: string; pipelineId: string }>();
const session = useScfdConsole();
const client = computed(() => session.client.value?.pipelineStages);
const filter = ref<DiscoveryFilter>(DiscoveryFilter.All);
const NoRows: CursorPage<PipelineDiscoveryModel> = { data: [], next: '', hasMore: false };
const { data: page, state: readState, land, reset } = createReadSlot(NoRows);
const rows = computed(() => page.value.data);
const loading = computed(() => !!client.value && readState.value === ReadState.Loading);
/** The cursor of each page from the first to the one shown; the first page takes none. */
const cursors = ref<readonly (string | undefined)[]>([undefined]);
const limit = 50;
const states = [
  { value: DiscoveryFilter.All, label: 'All' },
  { value: DiscoveryFilter.Pending, label: 'Pending' },
  { value: DiscoveryFilter.Captured, label: 'Captured' },
  { value: DiscoveryFilter.Failed, label: 'Failed' },
  { value: DiscoveryFilter.Gone, label: 'Gone' },
] as const;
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
function filterBy(value: DiscoveryFilter) {
  restart();
  filter.value = value;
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
watch(() => props.pipelineId, restart);
watch([client, () => props.pipelineId, cursors, filter], load, { immediate: true });
onScopeDispose(read.cancel);
</script>

<template>
  <section aria-label="Discoveries" class="min-w-0">
    <Card :padding="Padding.Xl" :radius="Radius.Xxl" class="grid min-w-0 gap-3">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <h2 class="font-semibold">Discoveries</h2>
        <div class="flex items-center gap-2 text-sm">
          <span>Status</span>
          <div class="w-32">
            <ChoicePicker :model-value="filter" :choices="states" label="Status" @update:model-value="filterBy" />
          </div>
        </div>
      </div>
      <p v-if="!client" class="text-sm text-muted-foreground" role="alert">Discoveries could not be loaded.</p>
      <ReadFailure
        v-else-if="readState === ReadState.Unavailable"
        what="Discoveries"
        :state="readState"
        :retry="load"
      />
      <p v-else-if="loading" class="text-sm text-muted-foreground" role="status">Loading discoveries…</p>
      <p v-else-if="!rows.length" class="text-sm text-muted-foreground">No discoveries on this page.</p>
      <Table v-else class="text-sm">
        <TableHead>
          <TableRow>
            <TableHeaderCell>Post</TableHeaderCell>
            <TableHeaderCell>Catalog</TableHeaderCell>
            <TableHeaderCell>Last seen</TableHeaderCell>
            <TableHeaderCell>Status</TableHeaderCell>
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
                >
                  {{ item.title || 'Untitled post' }}
                </ConsoleLink>
                <a
                  v-else-if="webUrlOf(item.url)"
                  :href="webUrlOf(item.url)"
                  target="_blank"
                  rel="noopener noreferrer"
                  class="break-words text-primary hover:underline"
                >
                  {{ item.title || 'Untitled post' }}
                </a>
                <span v-else class="break-words">{{ item.title || 'Untitled post' }}</span>
                <p v-if="item.publishedAtUtc" class="mt-0.5 text-xs text-muted-foreground">
                  published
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
              >
                Page
              </a>
              <span v-else class="text-muted-foreground">Page</span>
            </TableCell>
            <TableCell class="md:whitespace-nowrap">
              <time :datetime="item.lastSeenAtUtc" v-bind="{ title: agoOf(item.lastSeenAtUtc) }">
                {{ dateTimeOf(item.lastSeenAtUtc) }}
              </time>
            </TableCell>
            <TableCell>
              <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
                <InertPill :variant="StateTones[item.status]" v-bind="{ 'data-discovery-state': item.status }">
                  {{ item.status }}
                </InertPill>
                <span v-if="item.status === DiscoveryStatus.Pending" class="text-xs text-muted-foreground">
                  next capture {{ clockOf(item.nextDetailAtUtc) }}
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
          Previous
        </Button>
        <Button
          :size="Size.Sm"
          :variant="ButtonVariant.Outline"
          :is-disabled="!page.hasMore || loading"
          @click="showNext"
        >
          Next
        </Button>
      </div>
    </Card>
  </section>
</template>
