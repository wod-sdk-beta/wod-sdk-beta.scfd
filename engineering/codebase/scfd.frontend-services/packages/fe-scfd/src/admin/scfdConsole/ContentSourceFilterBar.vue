<script setup lang="ts">
import { computed, ref, useTemplateRef } from 'vue';
import { useResizeObserver } from '@wod-sdk-beta/fe/foundation/observers';
import {
  CollapsibleGroup,
  CollapsibleGroupContent,
  CollapsibleGroupTrigger,
  Tag,
  TagShape,
} from '@wod-sdk-beta/fe/presentation/display';
import {
  PillSelect,
  FilterSummary,
  FilterSummaryFiltersButton,
  SearchInput,
  type FilterSummaryLabels,
  SearchInputShape,
} from '@wod-sdk-beta/fe/presentation/forms';
import {
  ContentSourcePostSearchMaxLength,
  type ContentSourcePostFacet,
  type ContentSourcePostFilters,
  PostStatus,
  ContentSourcePostFilterKey,
  ContentSourcePostSortType,
} from '../../contracts';
import { kindGlyphOf, sectionGlyphOf, type GlyphName, Glyph } from './PostGlyphs';
import ContentSourceFilterPills from './ContentSourceFilterPills.vue';
import { bindContentSourceFilterAddress } from './UseContentSourceFilterAddress';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';
import { consoleTexts } from './ConsoleLanguage';

/** The source page's general filter bar, shared by the Posts and Processed tabs and fed by each tab's query. */
defineOptions({ name: 'ContentSourceFilterBar' });
const props = withDefaults(
  defineProps<{
    /** The last page's facets; the bar keeps showing them while the next page loads. */
    facets?: readonly ContentSourcePostFacet[];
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
    searchPlaceholder: undefined,
    searchLabel: undefined,
    label: undefined,
    syncsAddress: true,
  },
);
const texts = computed(() => consoleTexts().posts.filters);
const search = defineModel<string>('search', { required: true });
const filters = defineModel<ContentSourcePostFilters>('filters', { required: true });
const sort = defineModel<ContentSourcePostSortType>('sort', { required: true });

if (props.syncsAddress) bindContentSourceFilterAddress({ search, filters, sort });

const facetLabels = computed<Readonly<Record<ContentSourcePostFilterKey, string>>>(() => texts.value.facets);
const advancedKeys = ['section', 'language', 'availability'] as const;
const sortItems = computed<readonly { value: ContentSourcePostSortType; label: string; icon: GlyphName }[]>(() => [
  { value: ContentSourcePostSortType.Posted, label: texts.value.sorts.posted, icon: Glyph.Posted },
  { value: ContentSourcePostSortType.Collected, label: texts.value.sorts.collected, icon: Glyph.Collected },
  { value: ContentSourcePostSortType.Deleted, label: texts.value.sorts.deleted, icon: Glyph.Deleted },
]);

const facetOf = (key: ContentSourcePostFilterKey) => props.facets?.find((facet) => facet.key === key);
const chosen = (key: string) => filters.value[key] ?? [];
function choose(key: string, values: readonly string[]) {
  filters.value = { ...filters.value, [key]: values };
}
const glyphOf = (key: ContentSourcePostFilterKey, value: string): GlyphName => {
  if (key === ContentSourcePostFilterKey.Type) return kindGlyphOf(value);
  if (key === ContentSourcePostFilterKey.Section) return sectionGlyphOf(value);
  if (key === ContentSourcePostFilterKey.Language) return Glyph.Language;
  return value === PostStatus.Gone ? Glyph.Deleted : Glyph.Active;
};
const itemsOf = (key: ContentSourcePostFilterKey) =>
  (facetOf(key)?.options ?? []).map(({ value, label, count }) => ({
    value,
    label,
    count,
    icon: glyphOf(key, value),
  }));

const typeItems = computed(() => itemsOf(ContentSourcePostFilterKey.Type));
const sortModel = computed({
  get: () => [sort.value] as readonly string[],
  set: (values: readonly string[]) => {
    const next = values[0] as ContentSourcePostSortType | undefined;
    if (next) sort.value = next;
  },
});

/** The row's width without the type pills (px), measured at 1440 and 2560 on 2026-11-28. */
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
      label: `${facetLabels.value[key]}: ${facetOf(key)?.options.find((option) => option.value === value)?.label ?? value}`,
    })),
  ),
);
const advancedCount = computed(() => advancedPills.value.length);
const isFiltered = computed(
  () => search.value.trim() !== '' || Object.values(filters.value).some((values) => (values?.length ?? 0) > 0),
);
const summaryLabels = computed<FilterSummaryLabels>(() => ({
  match: texts.value.match,
  filters: texts.value.open,
  clear: texts.value.clear,
}));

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
  <CollapsibleGroup v-model:open="advancedOpen" class="flex min-h-0 min-w-0 flex-col gap-3">
    <div
      ref="strip"
      class="flex min-w-0 shrink-0 flex-wrap items-center gap-2.5"
      role="group"
      :aria-label="props.label ?? texts.label"
    >
      <div class="min-w-[min(100%,15rem)] flex-1">
        <SearchInput
          v-model="search"
          :shape="SearchInputShape.Pill"
          :placeholder="props.searchPlaceholder ?? texts.searchPlaceholder"
          v-bind="{ 'aria-label': props.searchLabel ?? texts.search, maxlength: ContentSourcePostSearchMaxLength }"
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
          :any-label="texts.anyType"
          class="h-10 w-44 gap-1 ps-1 pe-2.5"
          @update:model-value="choose('type', $event === null ? [] : typeof $event === 'string' ? [$event] : $event)"
        />
        <ContentSourceFilterPills
          v-else
          :label="facetLabels.type"
          :items="typeItems"
          :model-value="chosen('type')"
          @update:model-value="choose('type', $event)"
        />
      </template>
      <ContentSourceFilterPills v-model="sortModel" :label="texts.sort" :items="sortItems" is-single />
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

    <div v-if="advancedPills.length" class="flex min-h-7 shrink-0 flex-wrap items-center gap-2">
      <Tag
        v-for="pill in advancedPills"
        :key="`${pill.key}:${pill.value}`"
        :size="Size.Md"
        :shape="TagShape.Pill"
        :close-label="texts.remove(pill.label)"
        @close="remove(pill.key, pill.value)"
      >
        {{ pill.label }}
      </Tag>
    </div>

    <CollapsibleGroupContent class="min-h-0">
      <div
        class="flex max-h-full flex-wrap items-start gap-x-6 gap-y-4 overflow-y-auto overscroll-y-contain rounded-lg border border-border bg-muted/30 p-4"
      >
        <div v-for="key in advancedKeys" :key="key" class="grid min-w-0 gap-1.5">
          <span class="text-xs font-medium text-muted-foreground">{{ facetLabels[key] }}</span>
          <PillSelect
            v-if="key === ContentSourcePostFilterKey.Language"
            is-multiple
            :label="facetLabels.language"
            :options="facetOf('language')?.options ?? []"
            :model-value="chosen('language')"
            :any-label="texts.anyLanguage"
            class="h-10 w-52 gap-1 ps-1 pe-2.5"
            @update:model-value="
              choose('language', $event === null ? [] : typeof $event === 'string' ? [$event] : $event)
            "
          />
          <ContentSourceFilterPills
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
