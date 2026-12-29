<script setup lang="ts">
import { computed, onScopeDispose, ref, shallowRef, useTemplateRef, watch } from 'vue';
import {
  cursorPaging,
  useLoadMore,
  LoadMorePhase,
  LoadMoreStateExtensions,
} from '@wod-sdk-beta/fe/foundation/virtualization';
import { LoadMoreButton, NewItemsButton } from '@wod-sdk-beta/fe/presentation/actions';
import { DataRegion } from '@wod-sdk-beta/fe/presentation/feedback';
import { Grid } from '@wod-sdk-beta/fe/presentation/layout';
import {
  type ContentSourceOverviewModel,
  type ContentSourcePostFilters,
  type ContentSourceProcessedPage,
  type ContentSourceProcessedPostModel,
  ContentSourcePostSortType,
} from '../../contracts';
import { ContentSourceProcessedLimits } from '../../contracts/ProcessedModels';
import { postCardAspectClass, postGalleryMinColumnWidth } from './PostGalleryStyles';
import ProcessedPostCard from './ProcessedPostCard.vue';
import RefreshButton from './RefreshButton.vue';
import { useScfdConsole } from './ScfdConsole';
import ContentSourceFilterBar from './ContentSourceFilterBar.vue';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import {
  ContentSourceFilterBarAttribute,
  contentSourceFilterBarClass,
  contentSourceNewItemsClass,
} from './ContentSourceHeadStyles';
import { sameFilters, withoutEmptyFilters } from './UseContentSourcePostPages';
import { useLanguageListRead } from './UseLanguageRead';

/** What the AI passes made of a source's posts, one card per tagged post, under the shared `ContentSourceFilterBar`. */
defineOptions({ name: 'ContentSourceProcessedTab' });
const props = defineProps<{ source: ContentSourceOverviewModel }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().processing.list);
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
const chosenFilters = shallowRef<ContentSourcePostFilters>({});
/** Key → the values chosen; a new selection with the same values leaves the list as it is. */
const filters = computed({
  get: () => chosenFilters.value,
  set: (value: ContentSourcePostFilters) => {
    if (!sameFilters(value, chosenFilters.value)) chosenFilters.value = withoutEmptyFilters(value);
  },
});
const sort = ref<ContentSourcePostSortType>(ContentSourcePostSortType.Posted);
const filtered = computed(() => search.value.trim() !== '' || Object.keys(filters.value).length > 0);
/** The last page's counts and facets; kept while a reset loads, so the bar never blanks out. */
const facts = shallowRef<Omit<ContentSourceProcessedPage, 'items' | 'nextCursor'>>();

const pages = cursorPaging<ContentSourceProcessedPostModel>(async ({ cursor, limit, signal }) => {
  const result = await session.queryContentSourceProcessed(
    props.source.contentSourceId,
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
});
const keyOf = (post: ContentSourceProcessedPostModel) => post.postId;
const pageSizes = { minimum: ContentSourceProcessedLimits.default, maximum: ContentSourceProcessedLimits.max };
const loader = useLoadMore<ContentSourceProcessedPostModel, string>({
  source: pages,
  key: keyOf,
  list: grid,
  query: () => [props.source.contentSourceId, searchTerm.value, filters.value, sort.value],
  pageSizes,
  layout: 'grid',
  // A card is its 4:5 cover plus a short extraction summary; measured rows correct the estimate.
  cardAspectRatio: 4 / 7,
  onFailure: (failure, phase) => {
    const { moreFailed, updateFailed, loadFailed } = texts.value;
    session.reportReadFailure(
      phase === LoadMorePhase.Next ? moreFailed : phase === LoadMorePhase.Head ? updateFailed : loadFailed,
      failure,
    );
  },
});
useLanguageListRead(loader, pages, keyOf, () => pageSizes);
/** The count is pending until the first page of a search or filter lands, and after a failed read. */
const counting = computed(() => !facts.value || !LoadMoreStateExtensions.isSettled(loader.state.value));
</script>

<template>
  <div class="flex min-w-0 flex-col gap-4">
    <div :class="contentSourceFilterBarClass" v-bind="{ [ContentSourceFilterBarAttribute]: '' }">
      <ContentSourceFilterBar
        v-model:search="search"
        v-model:filters="filters"
        v-model:sort="sort"
        :facets="facts?.facets"
        :matched="facts?.matched ?? 0"
        :total="facts?.total ?? props.source.processedCount ?? 0"
        :is-counting="counting"
        :search-placeholder="texts.search"
        :search-label="texts.search"
        :label="texts.filter"
      >
        <template #summary-actions>
          <RefreshButton :label="texts.refresh" :refresh="loader.refresh" />
        </template>
      </ContentSourceFilterBar>
    </div>

    <DataRegion
      v-bind="loader.region.value"
      :empty-title="filtered ? texts.noMatch : texts.none"
      :empty-description="filtered ? undefined : texts.noneHint"
      :unavailable-title="texts.notLoaded"
      @retry="loader.refresh"
    >
      <NewItemsButton :loader="loader" :label="texts.newPosts" :class="contentSourceNewItemsClass" />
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
      <!-- A new button for a new language: the old one keeps what it last announced. -->
      <LoadMoreButton
        :key="consoleLocale()"
        :loader="loader"
        :label="texts.showMore"
        :announce-loaded="
          (added: number, loaded: number, total?: number) =>
            total === undefined ? texts.moreLoaded(added) : texts.moreLoadedOf(added, loaded, total)
        "
        :announce-end="texts.allLoaded"
      />
    </DataRegion>
  </div>
</template>
