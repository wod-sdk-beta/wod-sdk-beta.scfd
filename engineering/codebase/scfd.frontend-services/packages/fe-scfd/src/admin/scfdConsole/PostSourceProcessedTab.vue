<script setup lang="ts">
import { computed, onScopeDispose, ref, shallowRef, useTemplateRef, watch } from 'vue';
import { RefreshCw } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import {
  cursorPaging,
  useLoadMore,
  LoadMorePhase,
  LoadMoreStateExtensions,
} from '@wow-two-beta/fe/foundation/virtualization';
import {
  Button,
  LoadMoreButton,
  NewItemsButton,
  ButtonShape,
  ButtonVariant,
} from '@wow-two-beta/fe/presentation/actions';
import { DataRegion } from '@wow-two-beta/fe/presentation/feedback';
import { Grid } from '@wow-two-beta/fe/presentation/layout';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import {
  type PostSourceOverviewModel,
  type PostSourcePostFilters,
  type PostSourceProcessedPage,
  type PostSourceProcessedPostModel,
  PostSourcePostSortType,
} from '../../contracts';
import { PostSourceProcessedLimits } from '../../contracts/ProcessedModels';
import { postCardAspectClass, postGalleryMinColumnWidth } from './PostGalleryStyles';
import ProcessedPostCard from './ProcessedPostCard.vue';
import { useScfdConsole } from './ScfdConsole';
import PostSourceFilterBar from './PostSourceFilterBar.vue';
import {
  PostSourceFilterBarAttribute,
  postSourceFilterBarClass,
  postSourceNewItemsClass,
} from './PostSourceHeadStyles';
import { sameFilters, withoutEmptyFilters } from './UsePostSourcePostPages';
import { Size, Tone } from '@wow-two-beta/fe/foundation/styles';

/**
 * What the AI passes made of a source's posts, one card per tagged post, under the shared `PostSourceFilterBar` the Posts
 * tab uses too: a search, type pills, the Posted · Collected · Deleted sort, and the summary counting the matches
 * against every processed post (`12 of 88`), whose filters button opens the section, language and availability panel.
 * Pages load through `useLoadMore`, 30 to 90 cards at a time: the first page ends in `Show more`, and once pressed the
 * grid loads on by scroll. The tab reads again when it opens and when the browser tab regains focus; it never polls.
 * The Posts tab beside it shows what the source gave, untouched.
 */
defineOptions({ name: 'PostSourceProcessedTab' });
const props = defineProps<{ source: PostSourceOverviewModel }>();
const session = useScfdConsole();
const grid = useTemplateRef<InstanceType<typeof Grid>>('grid');

const SearchDelayMs = 250;
const search = ref('');
/** The search the list was read under: it trails the field by a short pause, so typing reads once. */
const searchTerm = ref('');
let delay: ReturnType<typeof setTimeout> | undefined;
watch(search, (text) => {
  clearTimeout(delay);
  if (text.trim() !== searchTerm.value) delay = setTimeout(() => (searchTerm.value = text.trim()), SearchDelayMs);
});
onScopeDispose(() => clearTimeout(delay));
const chosenFilters = shallowRef<PostSourcePostFilters>({});
/** Key → the values chosen; a new selection with the same values leaves the list as it is. */
const filters = computed({
  get: () => chosenFilters.value,
  set: (value: PostSourcePostFilters) => {
    if (!sameFilters(value, chosenFilters.value)) chosenFilters.value = withoutEmptyFilters(value);
  },
});
const sort = ref<PostSourcePostSortType>(PostSourcePostSortType.Posted);
const filtered = computed(() => search.value.trim() !== '' || Object.keys(filters.value).length > 0);
/** The last page's counts and facets; kept while a reset loads, so the bar never blanks out. */
const facts = shallowRef<Omit<PostSourceProcessedPage, 'items' | 'nextCursor'>>();

const loader = useLoadMore<PostSourceProcessedPostModel, string>({
  source: cursorPaging(async ({ cursor, limit, signal }) => {
    const result = await session.queryPostSourceProcessed(
      props.source.postSourceId,
      {
        ...(searchTerm.value ? { search: searchTerm.value } : {}),
        filters: filters.value,
        sortType: sort.value,
        limit,
        ...(cursor ? { cursor } : {}),
      },
      signal,
    );
    if (!result.ok) return result;
    const { items, nextCursor, ...counts } = result.value;
    if (!signal.aborted) facts.value = counts;
    return { ok: true as const, value: { items, next: nextCursor ?? null, total: counts.matched } };
  }),
  key: (post) => post.postId,
  list: grid,
  query: () => [props.source.postSourceId, searchTerm.value, filters.value, sort.value],
  pageSizes: { minimum: PostSourceProcessedLimits.default, maximum: PostSourceProcessedLimits.max },
  layout: 'grid',
  // A card is its 4:5 cover plus a short extraction summary; measured rows correct the estimate.
  cardAspectRatio: 4 / 7,
  onFailure: (failure, phase) =>
    session.reportReadFailure(
      phase === LoadMorePhase.Next
        ? 'Could not load more processed posts.'
        : phase === LoadMorePhase.Head
          ? 'Could not update processed posts.'
          : 'Could not load processed posts.',
      failure,
    ),
});
// `@wow-two-beta/fe/query`'s `useRefresh` needs TanStack, which this package does not take; the button waits here.
const refreshing = ref(false);
async function refresh() {
  refreshing.value = true;
  try {
    await loader.refresh();
  } finally {
    refreshing.value = false;
  }
}

/** The count is pending until the first page of a search or filter lands, and after a failed read. */
const counting = computed(() => !facts.value || !LoadMoreStateExtensions.isSettled(loader.state.value));
</script>

<template>
  <div class="flex min-w-0 flex-col gap-4">
    <div :class="postSourceFilterBarClass" v-bind="{ [PostSourceFilterBarAttribute]: '' }">
      <PostSourceFilterBar
        v-model:search="search"
        v-model:filters="filters"
        v-model:sort="sort"
        :facets="facts?.facets"
        :matched="facts?.matched ?? 0"
        :total="facts?.total ?? props.source.processedCount ?? 0"
        :is-counting="counting"
        search-placeholder="Search processed posts"
        search-label="Search processed posts"
        label="Filter processed posts"
      >
        <template #summary-actions>
          <Tooltip content="Refresh processed">
            <Button
              :variant="ButtonVariant.Ghost"
              :tone="Tone.Neutral"
              :size="Size.Sm"
              :shape="ButtonShape.Circle"
              aria-label="Refresh processed"
              :is-disabled="refreshing"
              :aria-busy="refreshing || undefined"
              @click="refresh"
            >
              <Icon :icon="RefreshCw" :size="16" :class="refreshing && 'animate-spin motion-reduce:animate-none'" />
            </Button>
          </Tooltip>
        </template>
      </PostSourceFilterBar>
    </div>

    <DataRegion
      v-bind="loader.region.value"
      :empty-title="filtered ? 'No processed post matches' : 'No processed posts yet'"
      :empty-description="filtered ? undefined : 'Posts appear here once tags are ready.'"
      unavailable-title="Could not load processed posts"
      @retry="refresh"
    >
      <NewItemsButton
        :loader="loader"
        :label="(count: number) => `${count} new processed ${count === 1 ? 'post' : 'posts'}`"
        :class="postSourceNewItemsClass"
      />
      <Grid
        ref="grid"
        :min-column-width="postGalleryMinColumnWidth"
        :gap="{ base: '3', sm: '4' }"
        class="items-start"
        v-bind="loader.listAttrs.value"
      >
        <template v-for="{ item: post, index, key } in loader.rows.value" :key="key">
          <ProcessedPostCard v-if="post" :source="props.source" :post="post" v-bind="loader.itemAttrs(index)" />
          <div
            v-else
            class="flex min-w-0 flex-col overflow-hidden rounded-2xl border border-border bg-card"
            aria-hidden="true"
            v-bind="loader.itemAttrs(index)"
          >
            <div class="animate-pulse bg-muted motion-reduce:animate-none" :class="postCardAspectClass"></div>
            <div class="flex flex-col gap-2 p-3">
              <div class="h-3 w-3/4 animate-pulse rounded bg-muted motion-reduce:animate-none"></div>
              <div class="h-3 w-1/2 animate-pulse rounded bg-muted motion-reduce:animate-none"></div>
            </div>
          </div>
        </template>
      </Grid>
      <LoadMoreButton
        :loader="loader"
        :announce-loaded="
          (added: number, loaded: number, total?: number) =>
            total === undefined ? `${added} more posts loaded` : `${added} more posts loaded, ${loaded} of ${total}`
        "
        :announce-end="(loaded: number) => `All ${loaded} posts loaded`"
      />
    </DataRegion>
  </div>
</template>
