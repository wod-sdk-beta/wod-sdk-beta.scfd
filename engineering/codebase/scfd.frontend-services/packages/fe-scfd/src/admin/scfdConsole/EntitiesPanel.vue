<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue';
import { Button, ButtonShape, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import { SearchInput, SearchInputShape } from '@wow-two-beta/fe/presentation/forms';
import { type EntityCalendarEntryModel, type EntitySummaryModel, EntityType } from '../../contracts';

import ChoicePicker from './ChoicePicker.vue';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import { kindGlyphOf } from './PostGlyphs';

import {
  cadenceWords,
  countsText,
  domainWords,
  entityKindWords,
  isoDay,
  monthHeading,
  occurrenceDates,
  occurrenceStatusWords,
  occurrenceTone,
  yearsOf,
} from './EntityWords';

import { dateOf } from './SourceWords';
import { useScfdConsole } from './ScfdConsole';

import { ReadState } from './ReadState';

import { Size } from '@wow-two-beta/fe/foundation/styles';
import { EntitiesView } from './EntitiesView';

import { PlaceKind } from './PlaceKind';

import { DaysPerYear, IsoYearMonthLength } from './TimeUnits';

/** How long typing waits before the search runs (ms). @internal */
const SearchDebounceMs = 250;

/**
 * The entities the open workspace's posts are about — one event across its editions, one listing across its ads — found
 * by name, type and year, each with the years it ran and its predicted next run. The calendar view lists the next
 * twelve months' occurrences by month, predicted ones marked.
 */
defineOptions({ name: 'EntitiesPanel' });
const session = useScfdConsole();
const { containerId } = session;

type View = 'list' | 'calendar';
const view = ref<View>('list');
const search = ref('');
const query = ref('');
const type = ref<'' | EntityType>('');
const year = ref('');
const entities = shallowRef<readonly EntitySummaryModel[]>([]);
const calendar = shallowRef<readonly EntityCalendarEntryModel[]>([]);
const state = ref<ReadState>(ReadState.Loading);
const SearchLimit = 100;
let read: AbortController | undefined;
let typing: ReturnType<typeof setTimeout> | undefined;

const TypeChoices = [
  { value: '', label: 'Any type' },
  { value: EntityType.Event, label: 'Events' },
  { value: EntityType.Listing, label: 'Listings' },
] as const;
const yearChoices = computed(() => [
  { value: '', label: 'Any year' },
  ...[...new Set([...yearsOf(entities.value).map(String), ...(year.value ? [year.value] : [])])]
    .sort((a, b) => b.localeCompare(a))
    .map((value) => ({ value, label: value })),
]);
const shown = computed(() =>
  year.value
    ? entities.value.filter((entity) => entity.years.some((row) => String(row.year) === year.value))
    : entities.value,
);
/** The search returns at most `SearchLimit` entities, newest first, and the year filter reads only those. */
const partial = computed(() => entities.value.length >= SearchLimit);
const countWords = computed(() => {
  const total = entities.value.length;
  const noun = total === 1 ? 'entity' : 'entities';
  return shown.value.length === total ? `${total} ${noun}` : `${shown.value.length} of ${total} ${noun}`;
});
const months = computed(() => {
  const groups = new Map<string, EntityCalendarEntryModel[]>();
  for (const entry of calendar.value) {
    const key = entry.occurrence.starts.slice(0, IsoYearMonthLength);
    groups.set(key, [...(groups.get(key) ?? []), entry]);
  }
  return [...groups.entries()].map(([key, entries]) => ({ key, heading: monthHeading(`${key}-01`), entries }));
});

async function load() {
  read?.abort();
  const controller = new AbortController();
  read = controller;
  state.value = ReadState.Loading;
  if (view.value === EntitiesView.Calendar) {
    const from = new Date();
    const to = new Date(from);
    to.setDate(to.getDate() + DaysPerYear);
    const result = await session.readEntityCalendar(
      { from: isoDay(from), to: isoDay(to), ...(type.value ? { type: type.value } : {}) },
      controller.signal,
    );
    if (controller.signal.aborted) return;
    state.value = result.ok ? ReadState.Ready : ReadState.Unavailable;
    if (result.ok) calendar.value = result.value;
    return;
  }
  const result = await session.searchEntities(
    { ...(query.value ? { q: query.value } : {}), ...(type.value ? { type: type.value } : {}), limit: SearchLimit },
    controller.signal,
  );
  if (controller.signal.aborted) return;
  state.value = result.ok ? ReadState.Ready : ReadState.Unavailable;
  if (result.ok) entities.value = result.value;
}

watch(search, (value) => {
  if (typing) clearTimeout(typing);
  typing = setTimeout(() => (query.value = value.trim()), SearchDebounceMs);
});
watch([containerId, query, type, view], load, { immediate: true });
onScopeDispose(() => {
  read?.abort();
  if (typing) clearTimeout(typing);
});

/**
 * A row's link stretches over the whole row through its `::after`, so the keyboard ring is drawn on that overlay, inside
 * the row where the list's rounded edge cannot clip it.
 */
const RowLinkClass =
  "min-w-0 truncate font-semibold outline-none after:absolute after:inset-0 after:content-[''] focus-visible:after:rounded-lg focus-visible:after:outline-2 focus-visible:after:-outline-offset-2 focus-visible:after:outline-ring";

function placeOf(entityId: string) {
  return { kind: PlaceKind.Entity, id: entityId } as const;
}
</script>

<template>
  <div class="flex min-w-0 flex-col gap-4">
    <div class="flex flex-wrap items-center gap-2.5">
      <div v-if="view === EntitiesView.List" class="min-w-[min(100%,15rem)] flex-1">
        <SearchInput
          v-model="search"
          :shape="SearchInputShape.Pill"
          placeholder="Search entities by name"
          v-bind="{ 'aria-label': 'Search entities', maxlength: 300 }"
          is-clearable
        />
      </div>
      <div class="flex flex-wrap items-center gap-2.5" role="group" aria-label="Filter entities">
        <div class="w-40 max-w-full"><ChoicePicker v-model="type" :choices="TypeChoices" label="Entity type" /></div>
        <div v-if="view === EntitiesView.List" class="w-36 max-w-full">
          <ChoicePicker v-model="year" :choices="yearChoices" label="Year" />
        </div>
      </div>
      <div class="ms-auto inline-flex rounded-full border border-border p-0.5" role="group" aria-label="Entities view">
        <Button
          v-for="option in ['list', 'calendar'] as const"
          :key="option"
          :size="Size.Sm"
          :variant="view === option ? ButtonVariant.Solid : ButtonVariant.Ghost"
          :shape="ButtonShape.Pill"
          :aria-pressed="view === option"
          @click="view = option"
        >
          {{ option === EntitiesView.List ? 'List' : 'Calendar' }}
        </Button>
      </div>
    </div>

    <p v-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">Loading entities…</p>
    <div v-else-if="state === ReadState.Unavailable" class="flex items-center gap-3 text-sm text-muted-foreground">
      <span role="status">Could not load entities.</span>
      <Button :variant="ButtonVariant.Outline" :size="Size.Sm" @click="load">Retry</Button>
    </div>

    <template v-else-if="view === EntitiesView.List">
      <p v-if="entities.length" class="text-sm text-muted-foreground" v-bind="{ 'data-entities-count': '' }">
        {{ countWords }}
        <template v-if="partial">· First {{ SearchLimit }} only. Narrow the search to see the rest.</template>
      </p>
      <p v-if="!shown.length" class="rounded-2xl border border-dashed border-border p-4 text-sm text-muted-foreground">
        {{ query || type || year ? 'No entity matches.' : 'No entities yet. They appear once posts are extracted.' }}
      </p>
      <ul v-else class="overflow-hidden rounded-2xl border border-border bg-card" aria-label="Entities">
        <li
          v-for="entity in shown"
          :key="entity.id"
          class="relative grid gap-1.5 border-b border-border px-5 py-3 last:border-b-0 hover:bg-muted/40"
        >
          <div class="flex min-w-0 flex-wrap items-center gap-2">
            <ConsoleLink :to="placeOf(entity.id)" :class="[RowLinkClass, 'text-sm']">
              {{ entity.name }}
            </ConsoleLink>
            <InertPill :variant="InertPillVariant.Info">
              <template #leading><PillIcon :name="kindGlyphOf(entity.entityType)" /></template>
              {{ entityKindWords(entity.entityType) }}
            </InertPill>
            <InertPill
              v-if="entity.primaryDomain"
              :variant="InertPillVariant.Outline"
              v-bind="{ title: entity.primaryDomain }"
            >
              {{ domainWords(entity.primaryDomain) }}
            </InertPill>
            <span class="text-xs text-muted-foreground">{{ cadenceWords(entity.cadence) }}</span>
          </div>
          <div class="flex min-w-0 flex-wrap items-center gap-1.5 text-xs text-muted-foreground">
            <InertPill
              v-for="row in entity.years"
              :key="row.year"
              :variant="row.predicted && !row.occurrences ? InertPillVariant.Dashed : InertPillVariant.Neutral"
              v-bind="{ title: `${row.occurrences} runs · ${row.posts} posts${row.predicted ? ' · predicted' : ''}` }"
            >
              {{ row.year }}
            </InertPill>
            <span v-if="entity.predicted">· next {{ dateOf(entity.predicted) }}</span>
            <span>· {{ countsText(entity) }}</span>
          </div>
        </li>
      </ul>
    </template>

    <template v-else>
      <p v-if="!months.length" class="rounded-2xl border border-dashed border-border p-4 text-sm text-muted-foreground">
        Nothing on the calendar for the next twelve months.
      </p>
      <section v-for="month in months" :key="month.key" class="grid gap-2" :aria-label="month.heading">
        <h2 class="text-sm font-semibold text-muted-foreground">{{ month.heading }}</h2>
        <ul class="overflow-hidden rounded-2xl border border-border bg-card">
          <li
            v-for="entry in month.entries"
            :key="entry.occurrence.id"
            class="relative flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1 border-b border-border px-5 py-2.5 last:border-b-0 hover:bg-muted/40"
          >
            <span class="w-32 shrink-0 text-xs tabular-nums">{{ occurrenceDates(entry.occurrence) }}</span>
            <ConsoleLink :to="placeOf(entry.entityId)" :class="[RowLinkClass, 'flex-1']">
              {{ entry.name }}
            </ConsoleLink>
            <span v-if="entry.occurrence.place?.city" class="text-xs text-muted-foreground">
              {{ entry.occurrence.place.city }}
            </span>
            <InertPill :variant="occurrenceTone(entry.occurrence)">
              {{ occurrenceStatusWords(entry.occurrence) }}
            </InertPill>
          </li>
        </ul>
      </section>
    </template>
  </div>
</template>
