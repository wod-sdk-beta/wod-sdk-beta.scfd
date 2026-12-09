<script setup lang="ts">
import { computed, ref, useTemplateRef } from 'vue';
import { useResizeObserver } from '@wow-two-beta/fe/foundation/observers';
import {
  CollapsibleGroup,
  CollapsibleGroupContent,
  CollapsibleGroupTrigger,
  Tag,
  TagShape,
} from '@wow-two-beta/fe/presentation/display';
import {
  PillSelect,
  FilterSummary,
  FilterSummaryFiltersButton,
  SearchInput,
  type FilterSummaryLabels,
  SearchInputShape,
} from '@wow-two-beta/fe/presentation/forms';
import {
  PostSourcePostSearchMaxLength,
  type PostSourcePostFacet,
  type PostSourcePostFilters,
  PostStatus,
  PostSourcePostFilterKey,
  PostSourcePostSortType,
} from '../../contracts';
import { kindGlyphOf, sectionGlyphOf, type GlyphName, Glyph } from './PostGlyphs';
import PostSourceFilterPills from './PostSourceFilterPills.vue';
import { bindPostSourceFilterAddress } from './UsePostSourceFilterAddress';
import { Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * The source page's general filter bar, shared by the Posts and Processed tabs and fed by each tab's query.
 *
 * Row: search · `type` pills · the sort pills (Posted · Collected · Deleted) · the tab's `#actions` (Refresh) ·
 * FilterSummary. The summary's filters button opens the advanced panel under the row — `section` pills, a `language`
 * dropdown with pills inside, `availability` pills — and applied advanced values show as removable pills. Clear empties
 * the search and every filter; the sort stays. The search, filters and sort are kept in the address (`q`, `type`,
 * `section`, `language`, `availability`, `sort`), and no other key is touched.
 *
 * Layout: the row wraps; `type` turns into a dropdown with its pills inside when the strip is narrower than its pills
 * need, measured on the strip itself, never by device. Touch: iterated at desktop width only for now (widths-automated
 * § iterate a redesign at desktop width); the touch pass runs once the design settles.
 */
defineOptions({ name: 'PostSourceFilterBar' });
const props = withDefaults(
  defineProps<{
    /** The last page's facets; the bar keeps showing them while the next page loads. */
    facets?: readonly PostSourcePostFacet[];
    matched: number;
    total: number;
    isCounting?: boolean;
    searchPlaceholder?: string;
    searchLabel?: string;
    /** Names the row's group of filters for assistive technology. */
    label?: string;
    /** Keeps the search, filters and sort in the address; off for a bar outside a page. */
    syncsAddress?: boolean;
  }>(),
  {
    facets: () => [],
    searchPlaceholder: "Search this source's posts",
    searchLabel: 'Search posts',
    label: 'Filter posts',
    syncsAddress: true,
  },
);
const search = defineModel<string>('search', { required: true });
const filters = defineModel<PostSourcePostFilters>('filters', { required: true });
const sort = defineModel<PostSourcePostSortType>('sort', { required: true });

if (props.syncsAddress) bindPostSourceFilterAddress({ search, filters, sort });

const facetLabels: Readonly<Record<PostSourcePostFilterKey, string>> = {
  type: 'Type',
  section: 'Section',
  language: 'Language',
  availability: 'Availability',
};
const advancedKeys = ['section', 'language', 'availability'] as const;
const sortItems: readonly { value: PostSourcePostSortType; label: string; icon: GlyphName }[] = [
  { value: PostSourcePostSortType.Posted, label: 'Posted', icon: Glyph.Posted },
  { value: PostSourcePostSortType.Collected, label: 'Collected', icon: Glyph.Collected },
  { value: PostSourcePostSortType.Deleted, label: 'Deleted', icon: Glyph.Deleted },
];

const facetOf = (key: PostSourcePostFilterKey) => props.facets?.find((facet) => facet.key === key);
const chosen = (key: string) => filters.value[key] ?? [];
function choose(key: string, values: readonly string[]) {
  filters.value = { ...filters.value, [key]: values };
}
const glyphOf = (key: PostSourcePostFilterKey, value: string, label: string): GlyphName => {
  if (key === PostSourcePostFilterKey.Type) return kindGlyphOf(value);
  if (key === PostSourcePostFilterKey.Section) return sectionGlyphOf(label);
  if (key === PostSourcePostFilterKey.Language) return Glyph.Language;
  return value === PostStatus.Gone ? Glyph.Deleted : Glyph.Active;
};
const itemsOf = (key: PostSourcePostFilterKey) =>
  (facetOf(key)?.options ?? []).map(({ value, label, count }) => ({
    value,
    label,
    count,
    icon: glyphOf(key, value, label),
  }));

const typeItems = computed(() => itemsOf(PostSourcePostFilterKey.Type));
const sortModel = computed({
  get: () => [sort.value] as readonly string[],
  set: (values: readonly string[]) => {
    const next = values[0] as PostSourcePostSortType | undefined;
    if (next) sort.value = next;
  },
});

/**
 * The row without the type pills, measured at 1440 and 2560 (2026-11-28): the search at its 15rem floor (240), the
 * sort pills (312), Refresh and the summary (301 on Posts, 334 on Processed), three 10px gaps and the pill track's 8px
 * padding. One type pill with its count measures 86–101px, so 100 each. Below the sum the pills turn into the
 * dropdown, so the row stays one line: at 1440 (a 1118px strip) five types take the dropdown.
 */
const RowWithoutTypes = 924;
const TypePillWidth = 100;
const strip = useTemplateRef<HTMLElement>('strip');
const stripWidth = ref(0);
useResizeObserver(strip, ({ contentRect }) => {
  if (contentRect.width > 0) stripWidth.value = contentRect.width;
});
const compactTypes = computed(
  () => stripWidth.value > 0 && stripWidth.value < RowWithoutTypes + typeItems.value.length * TypePillWidth,
);

const advancedOpen = ref(false);
/** The applied advanced values, one removable pill each. */
const advancedPills = computed(() =>
  advancedKeys.flatMap((key) =>
    chosen(key).map((value) => ({
      key,
      value,
      label: `${facetLabels[key]}: ${facetOf(key)?.options.find((option) => option.value === value)?.label ?? value}`,
    })),
  ),
);
const advancedCount = computed(() => advancedPills.value.length);
const isFiltered = computed(
  () => search.value.trim() !== '' || Object.values(filters.value).some((values) => (values?.length ?? 0) > 0),
);
const summaryLabels: FilterSummaryLabels = { match: '{matched} of {total}', filters: 'Filters', clear: 'Clear' };

function remove(key: string, value: string) {
  choose(
    key,
    chosen(key).filter((chosenValue) => chosenValue !== value),
  );
}
/** Empties the search and every filter; the sort stays. */
function clearAll() {
  search.value = '';
  filters.value = {};
}
</script>

<template>
  <CollapsibleGroup v-model:open="advancedOpen" class="flex min-w-0 flex-col gap-3">
    <div ref="strip" class="flex min-w-0 flex-wrap items-center gap-2.5" role="group" :aria-label="label">
      <div class="min-w-[min(100%,15rem)] flex-1">
        <SearchInput
          v-model="search"
          :shape="SearchInputShape.Pill"
          :placeholder="searchPlaceholder"
          v-bind="{ 'aria-label': searchLabel, maxlength: PostSourcePostSearchMaxLength }"
          is-clearable
        />
      </div>
      <template v-if="typeItems.length">
        <PillSelect
          v-if="compactTypes"
          is-multiple
          :label="facetLabels.type"
          :options="typeItems.map(({ value, label, count }) => ({ value, label, count }))"
          :model-value="chosen('type')"
          any-label="Any type"
          class="h-10 w-44 gap-1 rounded-full ps-1 pe-2.5"
          @update:model-value="choose('type', $event === null ? [] : typeof $event === 'string' ? [$event] : $event)"
        />
        <PostSourceFilterPills
          v-else
          :label="facetLabels.type"
          :items="typeItems"
          :model-value="chosen('type')"
          @update:model-value="choose('type', $event)"
        />
      </template>
      <PostSourceFilterPills v-model="sortModel" label="Sort posts" :items="sortItems" is-single />
      <div class="ms-auto flex flex-wrap items-center justify-end gap-2.5">
        <slot name="actions"></slot>
        <FilterSummary
          :matched="matched"
          :total="total"
          :is-filtered="isFiltered"
          :is-counting="isCounting"
          :active-filter-count="advancedCount"
          :labels="summaryLabels"
          has-filters
          @clear="clearAll"
        >
          <template #filters-trigger>
            <CollapsibleGroupTrigger as-child>
              <FilterSummaryFiltersButton />
            </CollapsibleGroupTrigger>
          </template>
          <template v-if="$slots['summary-actions']" #actions>
            <slot name="summary-actions"></slot>
          </template>
        </FilterSummary>
      </div>
    </div>

    <div v-if="advancedPills.length" class="flex min-h-7 flex-wrap items-center gap-2">
      <Tag
        v-for="pill in advancedPills"
        :key="`${pill.key}:${pill.value}`"
        :size="Size.Md"
        :shape="TagShape.Pill"
        :close-label="`Remove ${pill.label} filter`"
        @close="remove(pill.key, pill.value)"
      >
        {{ pill.label }}
      </Tag>
    </div>

    <CollapsibleGroupContent>
      <div class="flex flex-wrap items-start gap-x-6 gap-y-4 rounded-lg border border-border bg-muted/30 p-4">
        <div v-for="key in advancedKeys" :key="key" class="grid min-w-0 gap-1.5">
          <span class="text-xs font-medium text-muted-foreground">{{ facetLabels[key] }}</span>
          <PillSelect
            v-if="key === PostSourcePostFilterKey.Language"
            is-multiple
            :label="facetLabels.language"
            :options="facetOf('language')?.options ?? []"
            :model-value="chosen('language')"
            any-label="Any language"
            class="h-10 w-52 gap-1 rounded-full ps-1 pe-2.5"
            @update:model-value="
              choose('language', $event === null ? [] : typeof $event === 'string' ? [$event] : $event)
            "
          />
          <PostSourceFilterPills
            v-else
            :label="facetLabels[key]"
            :items="itemsOf(key)"
            :model-value="chosen(key)"
            @update:model-value="choose(key, $event)"
          />
        </div>
      </div>
    </CollapsibleGroupContent>
  </CollapsibleGroup>
</template>
