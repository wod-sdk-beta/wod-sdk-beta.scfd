<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed, onScopeDispose, ref, watch } from 'vue';
import { Button, ButtonShape, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { SearchInput, SearchInputShape } from '@wod-sdk-beta/fe/presentation/forms';
import {
  type SubjectCalendarEntryModel,
  type SubjectSummaryModel,
  type SubjectYearSummaryModel,
  SubjectType,
} from '../../contracts';

import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import ReadFailure from './ReadFailure.vue';
import { kindGlyphOf } from './PostGlyphs';

import {
  cadenceWords,
  countsText,
  subjectKindWords,
  isoDay,
  monthHeading,
  occurrenceDates,
  occurrenceStatusWords,
  occurrenceTone,
  yearsOf,
} from './SubjectWords';

import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { createLatestRead, createReadSlot } from './ConsoleRead';
import { dateOf } from './DateWords';
import { useScfdConsole } from './ScfdConsole';
import { useConsoleAddress } from './UseConsoleAddress';
import { useLanguageRead } from './UseLanguageRead';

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
const texts = computed(() => consoleTexts().subjects);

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
const list = createReadSlot<readonly SubjectSummaryModel[]>([]);
const upcoming = createReadSlot<readonly SubjectCalendarEntryModel[]>([]);
const { data: subjects } = list;
const { data: calendar } = upcoming;
const state = computed(() => (view.value === SubjectsView.Calendar ? upcoming : list).state.value);
const SearchLimit = 100;
let typing: ReturnType<typeof setTimeout> | undefined;

const typeChoices = computed(() => [
  { value: '' as const, label: texts.value.anyType },
  { value: SubjectType.Event, label: texts.value.types.event },
  { value: SubjectType.Listing, label: texts.value.types.listing },
]);
// The server lists no years of the pool, so recent ones are offered beside those the list holds.
const yearChoices = computed(() => {
  const next = new Date().getFullYear() + 1;
  const offered = [
    ...Array.from({ length: RecentYears }, (_, back) => String(next - back)),
    ...yearsOf(subjects.value).map(String),
    ...(year.value ? [year.value] : []),
  ];
  return [
    { value: '', label: texts.value.anyYear },
    ...[...new Set(offered)]
      .sort((a, b) => b.localeCompare(a, consoleLocale()))
      .map((value) => ({ value, label: value })),
  ];
});
/** The search returns at most `SearchLimit` subjects, newest first. */
const partial = computed(() => subjects.value.length >= SearchLimit);
const emptyWords = computed(() => (query.value || type.value || year.value ? texts.value.noMatch : texts.value.none));
const countWords = computed(() => texts.value.count(subjects.value.length));
const months = computed(() => {
  const groups = new Map<string, SubjectCalendarEntryModel[]>();
  for (const entry of calendar.value) {
    const key = entry.occurrence.starts.slice(0, IsoYearMonthLength);
    groups.set(key, [...(groups.get(key) ?? []), entry]);
  }
  return [...groups.entries()].map(([key, entries]) => ({ key, heading: monthHeading(`${key}-01`), entries }));
});

const read = createLatestRead(async (signal) => {
  relabel.cancel();
  if (view.value === SubjectsView.Calendar) {
    upcoming.state.value = ReadState.Loading;
    await upcoming.land(signal, () => readCalendar(signal));
  } else {
    list.state.value = ReadState.Loading;
    await list.land(signal, () => searchSubjects(signal));
  }
});

function readCalendar(signal: AbortSignal) {
  const from = new Date();
  const to = new Date(from);
  to.setDate(to.getDate() + DaysPerYear);
  return session.readSubjectCalendar(
    { from: isoDay(from), to: isoDay(to), ...(type.value ? { type: type.value } : {}) },
    signal,
  );
}

function searchSubjects(signal: AbortSignal) {
  return session.searchSubjects(
    {
      ...(query.value ? { q: query.value } : {}),
      ...(year.value ? { year: Number(year.value) } : {}),
      ...(type.value ? { type: type.value } : {}),
      limit: SearchLimit,
    },
    signal,
  );
}

/** Reads the listed subjects' labels in the next language, in place; the calendar shows none. */
const relabel = createLatestRead(async (signal) => {
  if (state.value !== ReadState.Ready || view.value === SubjectsView.Calendar) return;
  const result = await searchSubjects(signal);
  if (signal.aborted) return;
  if (result.ok) subjects.value = result.value;
  else session.reportReadFailure(consoleTexts().shared.notRefreshed(texts.value.read.subjects), result.failure);
});

watch(search, (value) => {
  if (typing) clearTimeout(typing);
  typing = setTimeout(() => (query.value = value.trim()), SearchDebounceMs);
});
watch(query, (value) => {
  if (search.value.trim() !== value) search.value = value;
});
watch([() => session.client.value, query, year, type, view], read.start, { immediate: true });
useLanguageRead(relabel.start);
onScopeDispose(() => {
  read.cancel();
  relabel.cancel();
  if (typing) clearTimeout(typing);
});

/** A row's link stretches over the row through `::after`, so the keyboard ring is drawn on that overlay. */
const RowLinkClass =
  "min-w-0 truncate font-semibold outline-none after:absolute after:inset-0 after:content-[''] focus-visible:after:rounded-lg focus-visible:after:outline-2 focus-visible:after:-outline-offset-2 focus-visible:after:outline-ring";

function placeOf(subjectId: string) {
  return { kind: PlaceKind.Subject, id: subjectId } as const;
}

/** A year's pill in words: `2 runs · 3 posts`, with `predicted` when the cadence named it. */
function yearTitle({ occurrences, posts, isPredicted }: SubjectYearSummaryModel) {
  const { yearTitle: counts, predicted } = texts.value;
  return [counts(occurrences, posts), isPredicted ? predicted : undefined].filter(Boolean).join(' · ');
}
</script>

<template>
  <div class="flex min-w-0 flex-col gap-4">
    <div class="flex flex-wrap items-center gap-2.5">
      <div v-if="view === SubjectsView.List" class="min-w-[min(100%,15rem)] flex-1">
        <SearchInput
          v-model="search"
          :shape="SearchInputShape.Pill"
          :placeholder="texts.search"
          v-bind="{ 'aria-label': texts.searchLabel, maxlength: 300 }"
          is-clearable
        />
      </div>
      <div class="flex flex-wrap items-center gap-2.5" role="group" :aria-label="texts.filters">
        <div class="w-40 max-w-full">
          <ChoicePicker v-model="type" :choices="typeChoices" :label="texts.typeFilter" />
        </div>
        <div v-if="view === SubjectsView.List" class="w-36 max-w-full">
          <ChoicePicker v-model="year" :choices="yearChoices" :label="texts.yearFilter" />
        </div>
      </div>
      <div
        class="ms-auto inline-flex rounded-full border border-border p-0.5"
        role="group"
        :aria-label="texts.viewSwitch"
      >
        <Button
          v-for="option in SubjectsView"
          :key="option"
          :size="Size.Sm"
          :variant="view === option ? ButtonVariant.Solid : ButtonVariant.Ghost"
          :shape="ButtonShape.Pill"
          :aria-pressed="view === option"
          @click="view = option"
        >
          {{ texts.views[option] }}
        </Button>
      </div>
    </div>

    <p v-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">{{ texts.loading }}</p>
    <ReadFailure
      v-else-if="state === ReadState.Unavailable"
      :what="view === SubjectsView.List ? texts.read.subjects : texts.read.calendar"
      :state="state"
      :retry="read.start"
    />

    <template v-else-if="view === SubjectsView.List">
      <p v-if="subjects.length" class="text-sm text-muted-foreground" v-bind="{ 'data-subjects-count': '' }">
        {{ countWords }}
        <template v-if="partial">· {{ texts.firstOnly(SearchLimit) }}</template>
      </p>
      <p
        v-if="!subjects.length"
        class="rounded-2xl border border-dashed border-border p-4 text-sm text-muted-foreground"
      >
        {{ emptyWords }}
      </p>
      <ul v-else class="overflow-hidden rounded-2xl border border-border bg-card" :aria-label="texts.list">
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
              {{ subject.primaryDomainLabel }}
            </InertPill>
            <span class="text-xs text-muted-foreground">{{ cadenceWords(subject.cadenceType) }}</span>
          </div>
          <div class="flex min-w-0 flex-wrap items-center gap-1.5 text-xs text-muted-foreground">
            <InertPill
              v-for="row in subject.years"
              :key="row.year"
              :variant="row.isPredicted && !row.occurrences ? InertPillVariant.Dashed : InertPillVariant.Neutral"
              v-bind="{ title: yearTitle(row) }"
            >
              {{ row.year }}
            </InertPill>
            <span v-if="subject.predicted">· {{ texts.next(dateOf(subject.predicted)) }}</span>
            <span>· {{ countsText(subject) }}</span>
          </div>
        </li>
      </ul>
    </template>

    <template v-else>
      <p v-if="!months.length" class="rounded-2xl border border-dashed border-border p-4 text-sm text-muted-foreground">
        {{ texts.nothingOnCalendar }}
      </p>
      <section v-for="month in months" :key="month.key" class="grid gap-2" :aria-label="month.heading">
        <h2 class="text-sm font-semibold text-muted-foreground">{{ month.heading }}</h2>
        <ul class="overflow-hidden rounded-2xl border border-border bg-card">
          <li
            v-for="entry in month.entries"
            :key="entry.occurrence.id"
            class="relative flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1 border-b border-border px-5 py-2.5 last:border-b-0 hover:bg-muted/40"
          >
            <span class="w-48 shrink-0 text-xs tabular-nums max-sm:w-full">
              {{ occurrenceDates(entry.occurrence) }}
            </span>
            <ConsoleLink :to="placeOf(entry.subjectId)" :class="[RowLinkClass, 'flex-1 max-sm:basis-full']">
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
