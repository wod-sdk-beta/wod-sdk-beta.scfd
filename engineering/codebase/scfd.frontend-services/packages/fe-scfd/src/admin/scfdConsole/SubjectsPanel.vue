<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed, onScopeDispose, ref, useTemplateRef, watch } from 'vue';
import { cursorPaging, LoadMorePhase, LoadMoreState, useLoadMore } from '@wod-sdk-beta/fe/foundation/virtualization';
import {
  Button,
  ButtonShape,
  ButtonVariant,
  LoadMoreButton,
  NewItemsButton,
} from '@wod-sdk-beta/fe/presentation/actions';
import { DataRegion } from '@wod-sdk-beta/fe/presentation/feedback';
import { SearchInput, SearchInputShape } from '@wod-sdk-beta/fe/presentation/forms';
import {
  type SubjectCalendarEntryModel,
  type SubjectSummaryModel,
  type SubjectYearSummaryModel,
  SubjectRouteConstants,
  SubjectType,
} from '../../contracts';

import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import ReadFailure from './ReadFailure.vue';
import { Glyph, kindGlyphOf } from './PostGlyphs';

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

import { consoleNow } from './ConsoleClock';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { createLatestRead, createReadSlot } from './ConsoleRead';
import { agoOf, dateOf, dateTimeOf } from './DateWords';
import { useScfdConsole } from './ScfdConsole';
import { useConsoleAddress } from './UseConsoleAddress';
import { useLanguageListRead } from './UseLanguageRead';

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
const isListed = computed(() => view.value === SubjectsView.List);
const { data: calendar, state: calendarState, land } = createReadSlot<readonly SubjectCalendarEntryModel[]>([]);
let typing: ReturnType<typeof setTimeout> | undefined;

/** The largest page the server gives, which is also all a search by name returns. @internal */
const PageSize = SubjectRouteConstants.maxSearchLimit;
const pageSizes = { minimum: PageSize, maximum: PageSize };
const rowList = useTemplateRef<HTMLElement>('rows');
const pages = cursorPaging<SubjectSummaryModel>(async ({ cursor, limit, signal }) => {
  const result = await session.searchSubjects(
    {
      ...(query.value ? { q: query.value } : {}),
      ...(year.value ? { year: Number(year.value) } : {}),
      ...(type.value ? { type: type.value } : {}),
      limit,
      ...(cursor ? { cursor } : {}),
    },
    signal,
  );
  if (!result.ok) return result;
  const { data, next, hasMore } = result.value;
  return { ok: true as const, value: { items: data, next: hasMore ? next : null } };
});
const keyOf = (subject: SubjectSummaryModel) => subject.id;
const loader = useLoadMore<SubjectSummaryModel>({
  source: pages,
  key: keyOf,
  list: rowList,
  query: () => [query.value, year.value, type.value],
  isEnabled: () => isListed.value && Boolean(session.client.value),
  pageSizes,
  estimatedRowHeight: 80,
  onFailure: (failure, phase) => {
    const { read, pages: words } = texts.value;
    session.reportReadFailure(
      phase === LoadMorePhase.Next
        ? words.moreNotLoaded
        : phase === LoadMorePhase.Head
          ? consoleTexts().shared.notRefreshed(read.subjects)
          : words.notLoaded,
      failure,
    );
  },
});
useLanguageListRead(loader, pages, keyOf, () => pageSizes);
const subjects = loader.items;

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
const isEnd = computed(() => loader.state.value === LoadMoreState.End);
const emptyWords = computed(() => (query.value || type.value || year.value ? texts.value.noMatch : texts.value.none));
/** How many subjects are loaded, and whether more wait: below in the list, or past what a search by name returns. */
const countWords = computed(() => {
  const { count, firstOnly, pages: words } = texts.value;
  const loaded = subjects.value.length;
  if (!isEnd.value) return words.loaded(loaded);
  return query.value && loaded >= PageSize ? `${count(loaded)} · ${firstOnly(PageSize)}` : count(loaded);
});
const months = computed(() => {
  const groups = new Map<string, SubjectCalendarEntryModel[]>();
  for (const entry of calendar.value) {
    const key = entry.occurrence.starts.slice(0, IsoYearMonthLength);
    groups.set(key, [...(groups.get(key) ?? []), entry]);
  }
  return [...groups.entries()].map(([key, entries]) => ({ key, heading: monthHeading(`${key}-01`), entries }));
});

/** Reads the calendar again; a change of language leaves it, as it shows no label of the server's. */
const readCalendar = createLatestRead(async (signal) => {
  const from = consoleNow();
  const to = new Date(from);
  to.setDate(to.getDate() + DaysPerYear);
  calendarState.value = ReadState.Loading;
  await land(signal, () =>
    session.readSubjectCalendar(
      { from: isoDay(from), to: isoDay(to), ...(type.value ? { type: type.value } : {}) },
      signal,
    ),
  );
});

watch(search, (value) => {
  if (typing) clearTimeout(typing);
  typing = setTimeout(() => (query.value = value.trim()), SearchDebounceMs);
});
watch(query, (value) => {
  if (search.value.trim() !== value) search.value = value;
});
watch(
  () => session.client.value,
  (_client, previous) => {
    // The first client starts the loader by itself.
    if (previous) loader.reset();
  },
);
// The list keeps its pages under the calendar; on its return it only looks for newer subjects.
watch(isListed, (isShown) => {
  if (isShown) void loader.refreshHead();
});
watch(
  [() => session.client.value, type, isListed],
  () => {
    if (isListed.value) readCalendar.cancel();
    else void readCalendar.start();
  },
  { immediate: true },
);
onScopeDispose(() => {
  readCalendar.cancel();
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
      <div v-if="isListed" class="min-w-[min(100%,15rem)] flex-1">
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
        <div v-if="isListed" class="w-36 max-w-full">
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

    <template v-if="isListed">
      <p v-if="subjects.length" class="text-sm text-muted-foreground" v-bind="{ 'data-subjects-count': '' }">
        {{ countWords }}
      </p>
      <DataRegion
        v-bind="loader.region.value"
        :empty-title="emptyWords"
        :unavailable-title="texts.pages.unavailable"
        :loading-label="texts.loading"
        @retry="loader.refresh"
      >
        <NewItemsButton :loader="loader" :label="texts.pages.newSubjects" />
        <ul
          ref="rows"
          class="overflow-hidden rounded-2xl border border-border bg-card"
          v-bind="{ 'aria-label': texts.list, ...loader.listAttrs.value }"
        >
          <template v-for="{ item: subject, index, key } in loader.rows.value" :key="key">
            <li
              v-if="!subject"
              aria-hidden="true"
              class="grid gap-2.5 border-b border-border px-5 py-3.5 last:border-b-0"
              v-bind="loader.itemAttrs(index)"
            >
              <span class="h-4 w-1/2 animate-pulse rounded bg-muted motion-reduce:animate-none"></span>
              <span class="h-4 w-1/3 animate-pulse rounded bg-muted motion-reduce:animate-none"></span>
            </li>
            <li
              v-else
              :aria-posinset="index + 1"
              :aria-setsize="isEnd ? subjects.length : -1"
              class="relative grid gap-1.5 border-b border-border px-5 py-3 last:border-b-0 hover:bg-muted/40"
              v-bind="loader.itemAttrs(index)"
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
                <InertPill
                  v-if="subject.goneAtUtc"
                  :variant="InertPillVariant.Outline"
                  v-bind="{ 'data-subject-gone': '' }"
                >
                  <template #leading><PillIcon :name="Glyph.Deleted" /></template>
                  {{ consoleTexts().posts.pills.removed }}
                  <time :datetime="subject.goneAtUtc" :title="dateTimeOf(subject.goneAtUtc)">
                    {{ agoOf(subject.goneAtUtc) }}
                  </time>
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
          </template>
        </ul>
        <!-- A new button for a new language: the old one keeps what it last announced. -->
        <LoadMoreButton
          :key="consoleLocale()"
          :loader="loader"
          :label="texts.pages.showMore"
          :announce-loaded="(_added: number, loaded: number) => texts.pages.loaded(loaded)"
          :announce-end="texts.count"
        />
      </DataRegion>
    </template>

    <p v-else-if="calendarState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
      {{ texts.loading }}
    </p>
    <ReadFailure
      v-else-if="calendarState === ReadState.Unavailable"
      :what="texts.read.calendar"
      :state="calendarState"
      :retry="readCalendar.start"
    />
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
