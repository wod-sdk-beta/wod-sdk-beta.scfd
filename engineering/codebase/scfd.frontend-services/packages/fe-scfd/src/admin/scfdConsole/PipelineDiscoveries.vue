<script setup lang="ts">
import { computed, ref, shallowRef, watch } from 'vue';
import { Button, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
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
} from '@wow-two-beta/fe/presentation/display';
import type { PipelineDiscoveryModel } from '../../contracts/PipelineStagesModel';

import ChoicePicker from './ChoicePicker.vue';
import { useScfdConsole } from './ScfdConsole';

import ConsoleLink from './ConsoleLink.vue';
import { agoOf, clockOf, dateTimeOf, webUrlOf } from './PostSourceWords';
import { DiscoveryStatus } from '../../contracts';

import { Padding, Radius, Size } from '@wow-two-beta/fe/foundation/styles';
import { DiscoveryFilter } from './DiscoveryFilter';

import { PlaceKind } from './PlaceKind';

/**
 * A section's previewed posts, a page at a time, filtered by state. From `md` up a table; below it the SDK `Table`
 * stacks each row into a labelled card. A row names its post (`Untitled post` when the preview carried no title) with
 * its stated publication, the catalog page it was seen on, when it was last seen (the exact time, its age on hover),
 * and its state as a toned pill; a pending post also says when its next capture is due. The post and catalog links
 * open only http(s) addresses; any other address shows as plain text.
 */
defineOptions({ name: 'PipelineDiscoveries' });
const props = defineProps<{ postSourceId: string; pipelineId: string }>();
const session = useScfdConsole();
const client = computed(() => session.client.value?.pipelineStages);
const state = ref<DiscoveryFilter>(DiscoveryFilter.All);
const rows = shallowRef<readonly PipelineDiscoveryModel[]>([]);
const loading = ref(false);
const error = ref(false);
const offset = ref(0);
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

function filterBy(value: DiscoveryFilter) {
  offset.value = 0;
  state.value = value;
}

watch(
  [client, () => props.pipelineId, offset, state],
  ([api, id, page, filter], _, cancel) => {
    rows.value = [];
    loading.value = !!api;
    error.value = false;
    if (!api) return;
    const controller = new AbortController();
    cancel(() => controller.abort());
    void api.discoveries(id, page, limit, filter === DiscoveryFilter.All ? undefined : filter, controller.signal).then(
      (result) => {
        if (controller.signal.aborted) return;
        if (result.ok) rows.value = result.value;
        error.value = !result.ok;
        loading.value = false;
      },
      () => {
        if (controller.signal.aborted) return;
        error.value = true;
        loading.value = false;
      },
    );
  },
  { immediate: true },
);
</script>

<template>
  <section aria-label="Discoveries" class="min-w-0">
    <Card :padding="Padding.Xl" :radius="Radius.Xxl" class="grid min-w-0 gap-3">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <h2 class="font-semibold">Discoveries</h2>
        <div class="flex items-center gap-2 text-sm">
          <span>Status</span>
          <div class="w-32">
            <ChoicePicker :model-value="state" :choices="states" label="Status" @update:model-value="filterBy" />
          </div>
        </div>
      </div>
      <p v-if="error || !client" class="text-sm text-destructive" role="alert">Discoveries could not be loaded.</p>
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
                  :to="{ kind: PlaceKind.Source, id: postSourceId, post: item.postId }"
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
      <div v-if="offset > 0 || rows.length === limit" class="flex gap-2">
        <Button
          :size="Size.Sm"
          :variant="ButtonVariant.Outline"
          :is-disabled="offset === 0 || loading"
          @click="offset -= limit"
        >
          Previous
        </Button>
        <Button
          :size="Size.Sm"
          :variant="ButtonVariant.Outline"
          :is-disabled="rows.length < limit || loading"
          @click="offset += limit"
        >
          Next
        </Button>
      </div>
    </Card>
  </section>
</template>
