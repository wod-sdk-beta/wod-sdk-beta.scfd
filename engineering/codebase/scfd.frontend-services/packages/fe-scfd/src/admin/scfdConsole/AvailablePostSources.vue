<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { RefreshCw } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { Button, ButtonShape, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import { EmptyState } from '@wow-two-beta/fe/presentation/display';
import { FilterSummary, SearchInput, SearchInputShape } from '@wow-two-beta/fe/presentation/forms';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import AvailablePostSourceItem from './AvailablePostSourceItem.vue';
import { CatalogKinds, catalogMatches } from './AvailablePostSourceWords';
import { useScfdConsole } from './ScfdConsole';
import { plural, PostSourceListSummaryLabels, GalleryView } from './PostSourceWords';
import { CatalogPostSourceState } from '../../contracts';
import { ReadState } from './ReadState';
import { Size, Tone } from '@wow-two-beta/fe/foundation/styles';

/**
 * Collect › Available, for operators: the registered sources this instance has not turned on — never turned on, or
 * turned off — under Events and Listings, as cards or rows, with search and **Turn on** on each. The page reads the
 * instance's catalog when it opens and again after every switch, never on the workspace refresh. The host owns the
 * Cards | Rows choice and passes it as `view`.
 *
 * The filter bar is one strip: the search, then the filter summary — `3 of 12 sources`, the icon-only refresh that
 * reads the catalog again, and clear, which empties the search.
 */
defineOptions({ name: 'AvailablePostSources' });
const props = withDefaults(defineProps<{ view?: GalleryView }>(), { view: GalleryView.Cards });
const session = useScfdConsole();
const { catalog, catalogState, canOperate } = session;
const search = ref('');

const available = computed(() => catalog.value.filter((entry) => entry.status !== CatalogPostSourceState.On));
const query = computed(() => search.value.trim().toLowerCase());
const matching = computed(() => available.value.filter((entry) => catalogMatches(entry, query.value)));
/** The matching entries under their kind, each section in name order; a kind with none is left out. */
const sections = computed(() =>
  CatalogKinds.map((item) => ({
    ...item,
    entries: matching.value.filter((entry) => entry.type === item.kind).sort((a, b) => a.name.localeCompare(b.name)),
  })).filter((section) => section.entries.length > 0),
);
/** The count waits while the catalog first loads, and after a failed read with nothing to show. */
const counting = computed(
  () => catalogState.value === ReadState.Loading || catalogState.value === ReadState.Unavailable,
);

const refreshing = ref(false);
async function refresh() {
  refreshing.value = true;
  try {
    await session.loadCatalog();
  } finally {
    refreshing.value = false;
  }
}

onMounted(() => void session.loadCatalog());
</script>

<template>
  <div class="flex flex-col gap-6" role="region" aria-label="Available sources">
    <div v-if="!canOperate" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState
        title="Available is for operators"
        description="An SCFD operator chooses which registered sources this instance uses."
      />
    </div>
    <template v-else>
      <div class="flex flex-wrap items-center gap-2.5 desktop:flex-nowrap">
        <div class="min-w-[min(100%,15rem)] flex-1">
          <SearchInput
            v-model="search"
            :shape="SearchInputShape.Pill"
            :placeholder="`Search ${available.length} sources`"
            v-bind="{ 'aria-label': 'Search available sources' }"
            is-clearable
          />
        </div>
        <div class="ms-auto flex shrink-0 items-center">
          <FilterSummary
            :matched="matching.length"
            :total="available.length"
            :is-filtered="query !== ''"
            :is-counting="counting"
            :labels="PostSourceListSummaryLabels"
            :has-filters="false"
            @clear="search = ''"
          >
            <template #actions>
              <Tooltip content="Refresh available sources">
                <Button
                  :variant="ButtonVariant.Ghost"
                  :tone="Tone.Neutral"
                  :size="Size.Sm"
                  :shape="ButtonShape.Circle"
                  aria-label="Refresh available sources"
                  :is-disabled="refreshing"
                  :aria-busy="refreshing || undefined"
                  @click="refresh"
                >
                  <Icon :icon="RefreshCw" :size="16" :class="refreshing && 'animate-spin motion-reduce:animate-none'" />
                </Button>
              </Tooltip>
            </template>
          </FilterSummary>
        </div>
      </div>

      <p v-if="catalogState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
        Loading available sources…
      </p>
      <div
        v-else-if="catalogState === ReadState.Unavailable"
        class="flex flex-wrap items-center gap-3 rounded-2xl border border-border p-4"
        role="status"
      >
        <p>Could not load the available sources.</p>
        <Button :variant="ButtonVariant.Outline" @click="session.loadCatalog">Retry</Button>
      </div>
      <div v-else-if="!available.length" class="rounded-2xl border border-border bg-card p-2">
        <EmptyState
          title="Every registered source is turned on."
          description="A source a later release registers shows up here, off until you turn it on."
        />
      </div>
      <template v-else>
        <div
          v-if="catalogState === ReadState.Stale"
          class="flex flex-wrap items-center gap-3 text-sm text-muted-foreground"
          role="status"
        >
          <p>Showing the last list. The latest refresh failed.</p>
          <Button :variant="ButtonVariant.Outline" @click="session.loadCatalog">Retry</Button>
        </div>
        <EmptyState v-if="!matching.length" title="No source matches" description="Try another search.">
          <template #actions>
            <Button :variant="ButtonVariant.Outline" @click="search = ''">Clear search</Button>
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
                {{ plural(section.entries.length, 'source') }}
              </span>
              <span class="h-px min-w-6 flex-1 bg-border" aria-hidden="true"></span>
            </header>
            <ul
              v-if="props.view === GalleryView.Rows"
              class="overflow-hidden rounded-2xl border border-border bg-card"
              :aria-label="section.heading"
            >
              <AvailablePostSourceItem v-for="entry in section.entries" :key="entry.key" :entry="entry" view="rows" />
            </ul>
            <ul v-else class="grid gap-3 md:grid-cols-2 xl:grid-cols-3" :aria-label="section.heading">
              <li v-for="entry in section.entries" :key="entry.key" class="flex min-w-0">
                <AvailablePostSourceItem class="flex-1" :entry="entry" view="cards" />
              </li>
            </ul>
          </section>
        </div>
      </template>
    </template>
  </div>
</template>
