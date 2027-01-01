<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { EmptyState } from '@wod-sdk-beta/fe/presentation/display';
import { FilterSummary, SearchInput, SearchInputShape } from '@wod-sdk-beta/fe/presentation/forms';
import AvailableContentSourceItem from './AvailableContentSourceItem.vue';
import { CatalogKinds, catalogMatches } from './AvailableContentSourceWords';
import { SharedTexts } from './texts/shared/SharedTexts';
import { SourcesTexts } from './texts/sources/SourcesTexts';
import { FormatLocale } from '../../to-extract/foundation/formatters/FormatLocale';
import { useScfdConsole } from './ScfdConsole';
import { ContentSourceListSummaryLabels, GalleryView } from './ContentSourceWords';
import { CatalogStatus } from '../../contracts';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import RefreshButton from './RefreshButton.vue';
import { ReadState } from './ReadState';
import { useTextFilterAddress } from '../../to-extract/router/hooks/UseFilterAddress';
import { useConsoleAddress } from './UseConsoleAddress';

/** Collect › Available: the registered sources this instance has not turned on, with search and **Turn on**. */
defineOptions({ name: 'AvailableContentSources' });
const props = withDefaults(defineProps<{ view?: GalleryView }>(), { view: GalleryView.Cards });
const session = useScfdConsole();
const texts = SourcesTexts;
const counts = SharedTexts.counts;
const { catalog, catalogState, canOperate } = session;
const search = ref('');
useTextFilterAddress({ q: { state: search, unset: '' } }, useConsoleAddress());

const available = computed(() => catalog.value.filter((entry) => entry.status !== CatalogStatus.On));
const query = computed(() => search.value.trim().toLowerCase());
const matching = computed(() => available.value.filter((entry) => catalogMatches(entry, query.value)));
/** The matching entries under their kind, each section in name order; a kind with none is left out. */
const sections = computed(() =>
  CatalogKinds.map((item) => ({
    ...item,
    entries: matching.value
      .filter((entry) => entry.type === item.kind)
      .sort((a, b) => a.name.localeCompare(b.name, FormatLocale)),
  })).filter((section) => section.entries.length > 0),
);
/** The count waits while the catalog first loads, and after a failed read with nothing to show. */
const counting = computed(() => !isReadKnown(catalogState.value));

onMounted(() => void session.loadCatalog());
</script>

<template>
  <div class="flex flex-col gap-6" role="region" :aria-label="texts.available.label">
    <div v-if="!canOperate" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState :title="texts.available.forOperators" :description="texts.available.forOperatorsDescription" />
    </div>
    <template v-else>
      <div class="flex flex-wrap items-center gap-2.5 desktop:flex-nowrap">
        <div class="min-w-[min(100%,15rem)] flex-1">
          <SearchInput
            v-model="search"
            :shape="SearchInputShape.Pill"
            :placeholder="counting ? texts.search : texts.searchCount(available.length)"
            v-bind="{ 'aria-label': texts.available.search }"
            is-clearable
          />
        </div>
        <div class="ms-auto flex shrink-0 items-center">
          <FilterSummary
            :matched="matching.length"
            :total="available.length"
            :is-filtered="query !== ''"
            :is-counting="counting"
            :labels="ContentSourceListSummaryLabels"
            :has-filters="false"
            v-bind="{ 'data-touch-change': 'compact-filter-summary' }"
            @clear="search = ''"
          >
            <template #actions>
              <RefreshButton :label="texts.available.refresh" :refresh="session.refreshCatalog" />
            </template>
          </FilterSummary>
        </div>
      </div>

      <ReadFailure :what="texts.read.available" :state="catalogState" :retry="session.refreshCatalog" />
      <p v-if="catalogState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
        {{ texts.available.loading }}
      </p>
      <div
        v-else-if="isReadKnown(catalogState) && !available.length"
        class="rounded-2xl border border-border bg-card p-2"
      >
        <EmptyState
          v-if="catalog.length"
          :title="texts.available.allOn"
          :description="texts.available.allOnDescription"
        />
        <EmptyState v-else :title="texts.available.none" :description="texts.available.noneDescription" />
      </div>
      <template v-else-if="isReadKnown(catalogState)">
        <EmptyState v-if="!matching.length" :title="texts.noMatch" :description="texts.available.noMatchDescription">
          <template #actions>
            <Button :variant="ButtonVariant.Outline" @click="search = ''">{{ texts.available.clearSearch }}</Button>
          </template>
        </EmptyState>
        <div v-else class="flex flex-col gap-7">
          <section
            v-for="section in sections"
            :key="section.kind"
            :aria-labelledby="`available-${section.kind}-title`"
            class="min-w-0"
          >
            <header class="mb-3 flex min-w-0 items-center gap-2">
              <h2 :id="`available-${section.kind}-title`" class="truncate text-lg font-semibold">
                {{ section.heading }}
              </h2>
              <span class="shrink-0 text-sm tabular-nums text-muted-foreground">
                {{ counts.sources(section.entries.length) }}
              </span>
              <span class="h-px min-w-6 flex-1 bg-border" aria-hidden="true"></span>
            </header>
            <ul
              v-if="props.view === GalleryView.Rows"
              class="overflow-hidden rounded-2xl border border-border bg-card"
              :aria-label="section.heading"
            >
              <AvailableContentSourceItem
                v-for="entry in section.entries"
                :key="entry.key"
                :entry="entry"
                view="rows"
              />
            </ul>
            <ul v-else class="grid gap-3 md:grid-cols-2 xl:grid-cols-3" :aria-label="section.heading">
              <li v-for="entry in section.entries" :key="entry.key" class="flex min-w-0">
                <AvailableContentSourceItem class="flex-1" :entry="entry" view="cards" />
              </li>
            </ul>
          </section>
        </div>
      </template>
    </template>
  </div>
</template>
