<script setup lang="ts">
import { computed, reactive, ref, useTemplateRef } from 'vue';
import { resolveElement } from '@wod-sdk-beta/fe/foundation/dom';
import { LoadMoreStateExtensions } from '@wod-sdk-beta/fe/foundation/virtualization';
import { LoadMoreButton, NewItemsButton } from '@wod-sdk-beta/fe/presentation/actions';
import { DataRegion } from '@wod-sdk-beta/fe/presentation/feedback';
import { Grid } from '@wod-sdk-beta/fe/presentation/layout';
import {
  type ContentSourceOverviewModel,
  type ContentSourcePostModel,
  PostStatus,
  ContentSourcePostFilterKey,
} from '../../contracts';

import { postGalleryMinColumnWidth } from './PostGalleryStyles';
import { labelsStatedBy } from './PostLabels';
import RefreshButton from './RefreshButton.vue';

import ContentSourceFilterBar from './ContentSourceFilterBar.vue';
import ContentSourcePostCard from './ContentSourcePostCard.vue';
import ContentSourcePostRow from './ContentSourcePostRow.vue';

import {
  ContentSourceFilterBarAttribute,
  contentSourceFilterBarClass,
  contentSourceNewItemsClass,
} from './ContentSourceHeadStyles';

import { useContentSourcePostPages } from './UseContentSourcePostPages';

import { GalleryView } from './ContentSourceWords';

import { consoleLocale, consoleTexts } from './ConsoleLanguage';

/** A source's posts under the shared `ContentSourceFilterBar`, as rows or cards, loaded through `useLoadMore`. */
defineOptions({ name: 'ContentSourcePostsTab' });
const props = withDefaults(defineProps<{ source: ContentSourceOverviewModel; view?: GalleryView }>(), {
  view: GalleryView.Rows,
});
const texts = computed(() => consoleTexts().posts);
const rowsList = useTemplateRef<HTMLElement>('post-list');
const cardsList = useTemplateRef<InstanceType<typeof Grid>>('post-cards');
const list = computed(() => rowsList.value ?? resolveElement(cardsList.value));
const { search, filters, sort, displayedFilters, page, loader } = useContentSourcePostPages(
  () => props.source,
  list,
  () => (props.view === GalleryView.Cards ? 'grid' : 'list'),
);
/** The one language every matching post shares, so the cards can drop their language pill. */
const uniformLanguage = computed(() => {
  const options = page.value?.facets
    .find((facet) => facet.key === ContentSourcePostFilterKey.Language)
    ?.options.filter((option) => option.count > 0);
  return options?.length === 1 && options[0]!.count === page.value?.matched ? options[0]!.value : undefined;
});
/** The source's post count from its overview, until the first page brings the query's own `total`. */
const contentSourceTotal = computed(
  () => props.source.postCount ?? props.source.sections.reduce((sum, section) => sum + section.posts, 0),
);
const narrowed = computed(() => search.value.trim() !== '' || Object.keys(filters.value).length > 0);
/** The count is pending until the first page of a search or filter lands, and after a failed read. */
const counting = computed(() => !page.value || !LoadMoreStateExtensions.isSettled(loader.state.value));
/** The labels a single-value filter (or a source's one language) already states, which the cards drop. */
const statedLabels = computed(() => {
  const shown = displayedFilters.value;
  return labelsStatedBy({
    section: shown.section ?? [],
    language: uniformLanguage.value ? [uniformLanguage.value] : (shown.language ?? []),
    state: shown.availability?.length === 1 && shown.availability[0] === PostStatus.Gone ? ['removed'] : [],
  });
});

/** The status line after each landed page and at the end: how many of the matching posts are loaded. */
function loadedWords(loaded: number) {
  return texts.value.list.loaded(loaded, loader.total.value ?? loaded);
}

/** Which image each card's carousel shows, by post. */
const imageIndexes = ref<Record<string, number>>({});
function imageIndexOf(post: ContentSourcePostModel) {
  return imageIndexes.value[post.postId] ?? 0;
}
function showImage(post: ContentSourcePostModel, index: number) {
  imageIndexes.value = { ...imageIndexes.value, [post.postId]: index };
}
// Retain a failed image's fallback when virtualization remounts the card.
const failedImages = reactive(new Set<string>());
</script>

<template>
  <div class="@container/filters flex min-w-0 flex-col gap-4">
    <div :class="contentSourceFilterBarClass" v-bind="{ [ContentSourceFilterBarAttribute]: '' }">
      <ContentSourceFilterBar
        v-model:search="search"
        v-model:filters="filters"
        v-model:sort="sort"
        :facets="page?.facets"
        :matched="page?.matched ?? 0"
        :total="page?.total ?? contentSourceTotal"
        :is-counting="counting"
      >
        <template #summary-actions>
          <RefreshButton :label="texts.list.refresh" :refresh="loader.refresh" />
        </template>
      </ContentSourceFilterBar>
    </div>
    <DataRegion
      v-bind="loader.region.value"
      :empty-title="narrowed ? texts.list.noMatch : texts.list.none"
      :empty-description="narrowed ? undefined : texts.list.noneNote"
      :unavailable-title="texts.list.unavailable"
      @retry="loader.refresh"
    >
      <NewItemsButton
        :loader="loader"
        :label="(count: number) => consoleTexts().shared.counts.newPosts(count)"
        :class="contentSourceNewItemsClass"
      />
      <div
        v-if="props.view === GalleryView.Rows"
        class="overflow-hidden rounded-2xl border border-border bg-card"
        role="table"
        :aria-label="texts.list.title"
        :aria-rowcount="(loader.total.value ?? 0) + 1"
      >
        <div
          role="row"
          class="grid grid-cols-[minmax(0,1fr)_minmax(7rem,max-content)_9rem_8rem] gap-4 border-b border-border px-5 py-2.5 text-xs font-semibold text-muted-foreground @max-[46rem]/filters:grid-cols-[minmax(0,1fr)_minmax(6rem,max-content)]"
        >
          <span role="columnheader">{{ texts.list.columns.post }}</span>
          <span role="columnheader">{{ texts.list.columns.kind }}</span>
          <span role="columnheader" class="@max-[46rem]/filters:hidden">{{ texts.list.columns.section }}</span>
          <span role="columnheader" class="@max-[46rem]/filters:hidden">{{ texts.list.columns.dates }}</span>
        </div>
        <div ref="post-list" role="rowgroup" v-bind="loader.listAttrs.value">
          <template v-for="{ item: post, index, key } in loader.rows.value" :key="key">
            <div
              v-if="!post"
              aria-hidden="true"
              class="grid min-h-16 grid-cols-[minmax(0,1fr)_minmax(7rem,max-content)_9rem_8rem] items-center gap-4 border-b border-border px-5 py-2.5 last:border-b-0 @max-[46rem]/filters:grid-cols-[minmax(0,1fr)_minmax(6rem,max-content)]"
              v-bind="loader.itemAttrs(index)"
            >
              <span class="h-4 w-3/4 animate-pulse rounded bg-muted motion-reduce:animate-none"></span>
              <span class="h-5 w-16 animate-pulse rounded-full bg-muted motion-reduce:animate-none"></span>
              <span
                class="h-4 w-20 animate-pulse rounded bg-muted motion-reduce:animate-none @max-[46rem]/filters:hidden"
              ></span>
              <span
                class="h-4 w-14 animate-pulse rounded bg-muted motion-reduce:animate-none @max-[46rem]/filters:hidden"
              ></span>
            </div>
            <ContentSourcePostRow
              v-else
              :source="props.source"
              :post="post"
              v-bind="{ 'aria-rowindex': index + 2, ...loader.itemAttrs(index) }"
            />
          </template>
        </div>
      </div>
      <Grid
        v-else
        ref="post-cards"
        as="ul"
        :min-column-width="postGalleryMinColumnWidth"
        :gap="{ base: '3', sm: '4' }"
        v-bind="{ 'aria-label': texts.list.title, ...loader.listAttrs.value }"
      >
        <template v-for="{ item: post, index, key } in loader.rows.value" :key="key">
          <li v-if="!post" aria-hidden="true" class="min-w-0" v-bind="loader.itemAttrs(index)">
            <div class="aspect-[4/5] animate-pulse rounded-2xl bg-muted motion-reduce:animate-none"></div>
          </li>
          <li
            v-else
            :aria-posinset="index + 1"
            :aria-setsize="loader.total.value ?? -1"
            v-bind="loader.itemAttrs(index)"
            class="min-w-0"
          >
            <ContentSourcePostCard
              :source="props.source"
              :post="post"
              :stated-labels="statedLabels"
              :failed-images="failedImages"
              :image-index="imageIndexOf(post)"
              @update:image-index="showImage(post, $event)"
              @image-failed="failedImages.add($event)"
            />
          </li>
        </template>
      </Grid>
      <!-- A new button for a new language: the old one keeps what it last announced. -->
      <LoadMoreButton
        :key="consoleLocale()"
        :loader="loader"
        :label="texts.list.showMore"
        :announce-loaded="(_added: number, loaded: number) => loadedWords(loaded)"
        :announce-end="loadedWords"
      />
    </DataRegion>
  </div>
</template>
