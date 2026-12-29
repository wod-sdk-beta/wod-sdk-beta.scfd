<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue';
import { Button, ButtonShape, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { SearchInput, SearchInputShape } from '@wod-sdk-beta/fe/presentation/forms';
import { type SubjectCalendarEntryModel, type SubjectSummaryModel, SubjectType } from '../../contracts';

import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import ReadFailure from './ReadFailure.vue';
import { kindGlyphOf } from './PostGlyphs';

import {
  cadenceWords,
  countsText,
  domainWords,
  subjectKindWords,
  isoDay,
  monthHeading,
  occurrenceDates,
  occurrenceStatusWords,
  occurrenceTone,
  yearsOf,
} from './SubjectWords';

import { dateOf } from './DateWords';
import { useScfdConsole } from './ScfdConsole';
import { useConsoleAddress } from './UseConsoleAddress';

import { ReadState } from './ReadState';

import { Size } from '@wod-sdk-beta/fe/foundation/styles';
import { SubjectsView } from './SubjectsView';
import { useTextFilterAddress } from '../../to-extract/router/hooks/UseFilterAddress';

import { PlaceKind } from './PlaceKind';

import { DaysPerYear, IsoYearMonthLength } from '../../to-extract/foundation/datetime/TimeUnits';

/** How long typing waits before the search runs (ms). @internal */
const SearchDebounceMs = 250;

/** The years the search takes, as the server's `SubjectQueryRules` bounds them. @internal */
const SearchYears = Array.from({ length: 2200 - 1900 + 1 }, (_, offset) => String(1900 + offset));

/** How many years, next year first, the picker offers even when no listed subject holds them. @internal */
const RecentYears = 10;

/** The subjects the workspace's posts are about, found by name, type and year, each with its years and next run. */
defineOptions({ name: 'SubjectsPanel' });
const session = useScfdConsole();

const view = ref<SubjectsView>(SubjectsView.List);
const query = ref('');
const type = ref<'' | SubjectType>('');
const year = ref('');
useTextFilterAddress(
  {
    q: { state: query, unset: '' },
    type: { state: type, unset: '', choices: Object.values(SubjectType) },
    year: { state: year, unset: '', choices: SearchYears },
    view: { state: view, unset: SubjectsView.List, choices: Object.values(SubjectsView) },
  },
  useConsoleAddress(),
);
/** The text as typed; `query` follows it once typing pauses. */
const search = ref(query.value);
const subjects = shallowRef<readonly SubjectSummaryModel[]>([]);
const calendar = shallowRef<readonly SubjectCalendarEntryModel[]>([]);
const state = ref<ReadState>(ReadState.Loading);
const SearchLimit = 100;
let read: AbortController | undefined;
let typing: ReturnType<typeof setTimeout> | undefined;

const TypeChoices = [
  { value: '', label: 'Any type' },
  { value: SubjectType.Event, label: 'Events' },
  { value: SubjectType.Listing, label: 'Listings' },
] as const;
// The server lists no years of the pool, so recent ones are offered beside those the list holds.
const yearChoices = computed(() => {
  const next = new Date().getFullYear() + 1;
  const offered = [
    ...Array.from({ length: RecentYears }, (_, back) => String(next - back)),
    ...yearsOf(subjects.value).map(String),
    ...(year.value ? [year.value] : []),
  ];
  return [
    { value: '', label: 'Any year' },
    ...[...new Set(offered)].sort((a, b) => b.localeCompare(a)).map((value) => ({ value, label: value })),
  ];
});
/** The search returns at most `SearchLimit` subjects, newest first. */
const partial = computed(() => subjects.value.length >= SearchLimit);
const emptyWords = computed(() =>
  query.value || type.value || year.value
    ? 'No subject matches.'
    : 'No subjects yet. They appear once posts are extracted.',
);
const countWords = computed(() => `${subjects.value.length} ${subjects.value.length === 1 ? 'subject' : 'subjects'}`);
const months = computed(() => {
  const groups = new Map<string, SubjectCalendarEntryModel[]>();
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
  if (view.value === SubjectsView.Calendar) {
    const from = new Date();
    const to = new Date(from);
    to.setDate(to.getDate() + DaysPerYear);
    const result = await session.readSubjectCalendar(
      { from: isoDay(from), to: isoDay(to), ...(type.value ? { type: type.value } : {}) },
      controller.signal,
    );
    if (controller.signal.aborted) return;
    state.value = result.ok ? ReadState.Ready : ReadState.Unavailable;
    if (result.ok) calendar.value = result.value;
    return;
  }
  const result = await session.searchSubjects(
    {
      ...(query.value ? { q: query.value } : {}),
      ...(year.value ? { year: Number(year.value) } : {}),
      ...(type.value ? { type: type.value } : {}),
      limit: SearchLimit,
    },
    controller.signal,
  );
  if (controller.signal.aborted) return;
  state.value = result.ok ? ReadState.Ready : ReadState.Unavailable;
  if (result.ok) subjects.value = result.value;
}

watch(search, (value) => {
  if (typing) clearTimeout(typing);
  typing = setTimeout(() => (query.value = value.trim()), SearchDebounceMs);
});
watch(query, (value) => {
  if (search.value.trim() !== value) search.value = value;
});
watch([() => session.client.value, query, year, type, view], load, { immediate: true });
onScopeDispose(() => {
  read?.abort();
  if (typing) clearTimeout(typing);
});

/** A row's link stretches over the row through `::after`, so the keyboard ring is drawn on that overlay. */
const RowLinkClass =
  "min-w-0 truncate font-semibold outline-none after:absolute after:inset-0 after:content-[''] focus-visible:after:rounded-lg focus-visible:after:outline-2 focus-visible:after:-outline-offset-2 focus-visible:after:outline-ring";

function placeOf(subjectId: string) {
  return { kind: PlaceKind.Subject, id: subjectId } as const;
}
</script>

<template>
  <div class="flex min-w-0 flex-col gap-4">
    <div class="flex flex-wrap items-center gap-2.5">
      <div v-if="view === SubjectsView.List" class="min-w-[min(100%,15rem)] flex-1">
        <SearchInput
          v-model="search"
          :shape="SearchInputShape.Pill"
          placeholder="Search subjects by name"
          v-bind="{ 'aria-label': 'Search subjects', maxlength: 300 }"
          is-clearable
        />
      </div>
      <div class="flex flex-wrap items-center gap-2.5" role="group" aria-label="Filter subjects">
        <div class="w-40 max-w-full"><ChoicePicker v-model="type" :choices="TypeChoices" label="Subject type" /></div>
        <div v-if="view === SubjectsView.List" class="w-36 max-w-full">
          <ChoicePicker v-model="year" :choices="yearChoices" label="Year" />
        </div>
      </div>
      <div class="ms-auto inline-flex rounded-full border border-border p-0.5" role="group" aria-label="Subjects view">
        <Button
          v-for="option in SubjectsView"
          :key="option"
          :size="Size.Sm"
          :variant="view === option ? ButtonVariant.Solid : ButtonVariant.Ghost"
          :shape="ButtonShape.Pill"
          :aria-pressed="view === option"
          @click="view = option"
        >
          {{ option === SubjectsView.List ? 'List' : 'Calendar' }}
        </Button>
      </div>
    </div>

    <p v-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">Loading subjects…</p>
    <ReadFailure
      v-else-if="state === ReadState.Unavailable"
      :what="view === SubjectsView.List ? 'The subjects' : 'The calendar'"
      :state="state"
      :retry="load"
    />

    <template v-else-if="view === SubjectsView.List">
      <p v-if="subjects.length" class="text-sm text-muted-foreground" v-bind="{ 'data-subjects-count': '' }">
        {{ countWords }}
        <template v-if="partial">· First {{ SearchLimit }} only. Narrow the search to see the rest.</template>
      </p>
      <p
        v-if="!subjects.length"
        class="rounded-2xl border border-dashed border-border p-4 text-sm text-muted-foreground"
      >
        {{ emptyWords }}
      </p>
      <ul v-else class="overflow-hidden rounded-2xl border border-border bg-card" aria-label="Subjects">
        <li
          v-for="subject in subjects"
          :key="subject.id"
          class="relative grid gap-1.5 border-b border-border px-5 py-3 last:border-b-0 hover:bg-muted/40"
        >
          <div class="flex min-w-0 flex-wrap items-center gap-2">
            <ConsoleLink :to="placeOf(subject.id)" :class="[RowLinkClass, 'text-sm']">
              {{ subject.name }}
            </ConsoleLink>
            <InertPill :variant="InertPillVariant.Info">
              <template #leading><PillIcon :name="kindGlyphOf(subject.subjectType)" /></template>
              {{ subjectKindWords(subject.subjectType) }}
            </InertPill>
            <InertPill
              v-if="subject.primaryDomain"
              :variant="InertPillVariant.Outline"
              v-bind="{ title: subject.primaryDomain }"
            >
              {{ domainWords(subject.primaryDomain) }}
            </InertPill>
            <span class="text-xs text-muted-foreground">{{ cadenceWords(subject.cadenceType) }}</span>
          </div>
          <div class="flex min-w-0 flex-wrap items-center gap-1.5 text-xs text-muted-foreground">
            <InertPill
              v-for="row in subject.years"
              :key="row.year"
              :variant="row.isPredicted && !row.occurrences ? InertPillVariant.Dashed : InertPillVariant.Neutral"
              v-bind="{ title: `${row.occurrences} runs · ${row.posts} posts${row.isPredicted ? ' · predicted' : ''}` }"
            >
              {{ row.year }}
            </InertPill>
            <span v-if="subject.predicted">· next {{ dateOf(subject.predicted) }}</span>
            <span>· {{ countsText(subject) }}</span>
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
            <ConsoleLink :to="placeOf(entry.subjectId)" :class="[RowLinkClass, 'flex-1']">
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
